using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.Serialization;
using System.Threading;
using System.Xml;
using Microsoft.VisualBasic.FileIO;
using CommunityToolkit.Mvvm.ComponentModel;
using Grabacr07.KanColleViewer.Composition;
using Grabacr07.KanColleViewer.Controls.Globalization;
using Grabacr07.KanColleWrapper;

namespace MaterialChartPlugin.Models
{
    public class MaterialLog : ObservableObject, IDisposable
    {
        static readonly string localDirectoryPath = Settings.SettingsProviders.DataDirectoryPath;

        static readonly string saveFileName = "materiallog.dat";

        static string SaveFilePath => Path.Combine(localDirectoryPath, saveFileName);

        private MaterialChartPlugin plugin;

        private readonly object _historyLock = new();

        private readonly SemaphoreSlim _writeSemaphore = new(1, 1);

        private bool _isDisposed = false;

        private static readonly DataContractSerializer serializer =
            new DataContractSerializer(typeof(List<TimeMaterialsPair>));

        private static readonly DataContractSerializer exportSerializer =
            new DataContractSerializer(typeof(MaterialChartExportData));

        private static readonly byte[] exportFileMagic = Encoding.ASCII.GetBytes("KCVMCV1");

        private static XmlDictionaryReaderQuotas CreateReaderQuotas() => new XmlDictionaryReaderQuotas
        {
            MaxDepth = 64,
            MaxStringContentLength = 1024 * 1024 * 3,
            MaxNameTableCharCount = 1024 * 1024 * 3,
        };

        #region HasLoaded変更通知プロパティ
        public bool HasLoaded
        {
            get { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        }
        #endregion

        public ObservableCollection<TimeMaterialsPair> History { get; private set; }

        public MaterialLog(MaterialChartPlugin plugin)
        {
            this.plugin = plugin;
        }

        public async Task LoadAsync()
        {
            await LoadAsync(SaveFilePath, isImport: false);
        }

        private async Task LoadAsync(string filePath, bool isImport)
        {
            await _writeSemaphore.WaitAsync();
            try
            {
                bool wasLoaded;
                lock (_historyLock)
                {
                    if (_isDisposed) return;
                    wasLoaded = this.HasLoaded;
                    this.HasLoaded = false;
                }

                List<TimeMaterialsPair> list;
                IReadOnlyList<SenkaDataPoint> senkaData = Array.Empty<SenkaDataPoint>();
                try
                {
                    if (string.Equals(Path.GetExtension(filePath), ".csv", StringComparison.OrdinalIgnoreCase))
                    {
                        var csvData = await Task.Run(() => LoadCsv(filePath));
                        list = csvData.Materials;
                        senkaData = csvData.Senka;
                    }
                    else
                    {
                        var binaryData = await Task.Run(() => LoadBinary(filePath));
                        list = binaryData.Materials;
                        senkaData = binaryData.Senka;
                    }

                    if (isImport)
                    {
                        if (senkaData.Count > 0
                            && (plugin.SenkaProvider is not ISenkaImportProvider senkaImporter
                                || !senkaImporter.ImportSenkaSeries(senkaData)))
                            throw new InvalidOperationException(ResourceService.Current["MaterialChart_SenkaImportUnavailable"]);

                        var materials = KanColleClient.Current.Homeport.Materials;
                        list.Add(new TimeMaterialsPair(DateTime.Now, materials.Fuel, materials.Ammunition, materials.Steel,
                            materials.Bauxite, materials.InstantRepairMaterials, materials.DevelopmentMaterials,
                            materials.InstantBuildMaterials, materials.ImprovementMaterials));
                    }
                }
                catch (FileNotFoundException) when (!isImport)
                {
                    list = new List<TimeMaterialsPair>();
                }
                catch (DirectoryNotFoundException) when (!isImport)
                {
                    list = new List<TimeMaterialsPair>();
                }
                catch (Exception ex)
                {
                    lock (_historyLock)
                    {
                        if (!_isDisposed)
                        {
                            if (History is null) SetHistory(Array.Empty<TimeMaterialsPair>());
                            this.HasLoaded = isImport && wasLoaded;
                        }
                    }
                    var message = ResourceService.Current[isImport ? "MaterialChart_ImportLoadFailed" : "MaterialChart_LoadFailedDetail"];
                    plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                        "MaterialChartPlugin.LoadFailed", ResourceService.Current["MaterialChart_LoadFailed"],
                        string.Format(ResourceService.Current["MaterialChart_ErrorCause"], message, ex.GetType().Name, ex.Message)));
                    System.Diagnostics.Debug.WriteLine($"MaterialLog: Load exception - {ex}");
                    return;
                }

                lock (_historyLock)
                {
                    if (_isDisposed) return;
                    SetHistory(list);
                }

                if (isImport)
                {
                    try
                    {
                        await SaveCoreAsync(localDirectoryPath, SaveFilePath);
                    }
                    catch (Exception ex)
                    {
                        plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                            "MaterialChartPlugin.SaveFailed", ResourceService.Current["MaterialChart_SaveFailed"],
                            string.Format(ResourceService.Current["MaterialChart_ImportSaveFailed"], ex.Message)));
                        System.Diagnostics.Debug.WriteLine($"MaterialLog: Import save exception - {ex}");
                        return;
                    }
                }

                lock (_historyLock)
                {
                    if (!_isDisposed) this.HasLoaded = true;
                }
                if (isImport)
                {
                    plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                        "MaterialChartPlugin.ImportComplete", ResourceService.Current["MaterialChart_ImportComplete"],
                        ResourceService.Current["MaterialChart_ImportSuccess"]));
                }
            }
            finally
            {
                _writeSemaphore.Release();
            }
        }

        private sealed record MaterialImportData(List<TimeMaterialsPair> Materials, List<SenkaDataPoint> Senka);

        private static MaterialImportData LoadCsv(string filePath)
        {
            using var parser = new TextFieldParser(filePath, Encoding.UTF8, detectEncoding: true)
            {
                TextFieldType = FieldType.Delimited,
                HasFieldsEnclosedInQuotes = true,
                TrimWhiteSpace = false,
            };
            parser.SetDelimiters(",");

            var materials = new List<TimeMaterialsPair>();
            var senkaData = new List<SenkaDataPoint>();
            var rowNumber = 0;
            var headerSeen = false;
            var hasSenkaColumns = false;
            while (!parser.EndOfData)
            {
                string[] fields;
                try
                {
                    fields = parser.ReadFields() ?? Array.Empty<string>();
                }
                catch (MalformedLineException ex)
                {
                    throw new FormatException(GetInvalidCsvRowMessage(parser.ErrorLineNumber), ex);
                }

                rowNumber++;
                if (fields.Length == 0 || fields.All(string.IsNullOrWhiteSpace))
                    continue;
                var header = fields[0].Trim();
                if (!headerSeen && (string.Equals(header, "時刻", StringComparison.Ordinal)
                    || string.Equals(header, "資材時刻", StringComparison.Ordinal)))
                {
                    headerSeen = true;
                    hasSenkaColumns = fields.Length == 11
                        && string.Equals(fields[9].Trim(), "戦果時刻", StringComparison.Ordinal)
                        && string.Equals(fields[10].Trim(), "戦果", StringComparison.Ordinal);
                    continue;
                }

                if (hasSenkaColumns)
                {
                    if (fields.Length != 11)
                        throw new FormatException(GetInvalidCsvRowMessage(rowNumber));
                }
                else if (fields.Length < 9)
                {
                    throw new FormatException(GetInvalidCsvRowMessage(rowNumber));
                }

                if (!hasSenkaColumns || !fields.Take(9).All(string.IsNullOrWhiteSpace))
                {
                    var dateFieldCount = hasSenkaColumns ? 1 : fields.Length - 8;
                    var dateText = hasSenkaColumns ? fields[0] : string.Join(",", fields.Take(dateFieldCount));
                    if (!DateTime.TryParse(dateText, CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out var dateTime)
                        && !DateTime.TryParse(dateText, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out dateTime))
                        throw new FormatException(GetInvalidCsvRowMessage(rowNumber));

                    var values = new int[8];
                    var valueStartIndex = hasSenkaColumns ? 1 : dateFieldCount;
                    for (var i = 0; i < values.Length; i++)
                    {
                        var valueText = fields[valueStartIndex + i];
                        if (!int.TryParse(valueText, NumberStyles.Integer, CultureInfo.CurrentCulture, out values[i])
                            && !int.TryParse(valueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
                            throw new FormatException(GetInvalidCsvRowMessage(rowNumber));
                    }

                    materials.Add(new TimeMaterialsPair(dateTime, values[0], values[1], values[2], values[3], values[4],
                        values[5], values[6], values[7]));
                }

                if (hasSenkaColumns)
                {
                    var senkaTimeText = fields[9];
                    var senkaValueText = fields[10];
                    var hasSenkaTime = !string.IsNullOrWhiteSpace(senkaTimeText);
                    var hasSenkaValue = !string.IsNullOrWhiteSpace(senkaValueText);
                    if (hasSenkaTime != hasSenkaValue)
                        throw new FormatException(GetInvalidCsvRowMessage(rowNumber));
                    if (hasSenkaTime)
                    {
                        if (!DateTime.TryParse(senkaTimeText, CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out var senkaTime)
                            && !DateTime.TryParse(senkaTimeText, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out senkaTime))
                            throw new FormatException(GetInvalidCsvRowMessage(rowNumber));
                        if (!double.TryParse(senkaValueText, NumberStyles.Float, CultureInfo.InvariantCulture, out var senkaValue)
                            && !double.TryParse(senkaValueText, NumberStyles.Float, CultureInfo.CurrentCulture, out senkaValue))
                            throw new FormatException(GetInvalidCsvRowMessage(rowNumber));
                        if (!double.IsFinite(senkaValue) || senkaValue < 0)
                            throw new FormatException(GetInvalidCsvRowMessage(rowNumber));

                        senkaData.Add(new SenkaDataPoint(senkaTime, senkaValue));
                    }
                }
            }

            if (materials.Count == 0 && senkaData.Count == 0)
                throw new SerializationException(ResourceService.Current["MaterialChart_EmptyHistory"]);

            return new MaterialImportData(materials, senkaData);
        }

        private static MaterialImportData LoadBinary(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            if (HasExportFileMagic(stream))
            {
                using var reader = XmlDictionaryReader.CreateBinaryReader(stream, CreateReaderQuotas());
                var exportData = (MaterialChartExportData)exportSerializer.ReadObject(reader)
                    ?? throw new SerializationException(ResourceService.Current["MaterialChart_EmptyHistory"]);
                if (exportData.Version != 1 || exportData.Materials is null || exportData.Senka is null
                    || exportData.Senka.Any(point => point is null))
                    throw new SerializationException(ResourceService.Current["MaterialChart_EmptyHistory"]);

                var senkaData = exportData.Senka.Select(point => new SenkaDataPoint(point.Time, point.Value)).ToList();
                return new MaterialImportData(exportData.Materials, senkaData);
            }

            using var legacyReader = XmlDictionaryReader.CreateBinaryReader(stream, CreateReaderQuotas());
            var materials = (List<TimeMaterialsPair>)serializer.ReadObject(legacyReader)
                ?? throw new SerializationException(ResourceService.Current["MaterialChart_EmptyHistory"]);
            return new MaterialImportData(materials, new List<SenkaDataPoint>());
        }

        private static bool HasExportFileMagic(Stream stream)
        {
            var buffer = new byte[exportFileMagic.Length];
            var bytesRead = 0;
            while (bytesRead < buffer.Length)
            {
                var read = stream.Read(buffer, bytesRead, buffer.Length - bytesRead);
                if (read == 0) break;
                bytesRead += read;
            }

            if (bytesRead == buffer.Length && buffer.SequenceEqual(exportFileMagic))
                return true;

            stream.Position = 0;
            return false;
        }

        [DataContract(Name = "MaterialChartExportData")]
        private sealed class MaterialChartExportData
        {
            public MaterialChartExportData() { }

            [DataMember(Order = 1)]
            public int Version { get; set; }

            [DataMember(Order = 2)]
            public List<TimeMaterialsPair> Materials { get; set; } = new();

            [DataMember(Order = 3)]
            public List<ExportSenkaDataPoint> Senka { get; set; } = new();
        }

        [DataContract]
        private sealed class ExportSenkaDataPoint
        {
            public ExportSenkaDataPoint() { }

            [DataMember(Order = 1)]
            public DateTime Time { get; set; }

            [DataMember(Order = 2)]
            public double Value { get; set; }
        }

        private static string GetInvalidCsvRowMessage(long rowNumber) =>
            string.Format(ResourceService.Current["MaterialChart_InvalidCsvRow"], rowNumber);

        public async Task SaveAsync()
        {
            try
            {
                await _writeSemaphore.WaitAsync();
                try
                {
                    lock (_historyLock)
                    {
                        if (_isDisposed || !HasLoaded) return;
                    }
                    await SaveCoreAsync(localDirectoryPath, SaveFilePath);
                }
                finally
                {
                    _writeSemaphore.Release();
                }
            }
            catch (Exception ex)
            {
                plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                    "MaterialChartPlugin.SaveFailed", ResourceService.Current["MaterialChart_SaveFailed"],
                    string.Format(ResourceService.Current["MaterialChart_SaveFailedDetail"], ex.GetType().Name, ex.Message)));
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        private async Task SaveAsync(string directoryPath, string filePath,
            IReadOnlyList<SenkaDataPoint> senkaData, Action onSuccess)
        {
            await _writeSemaphore.WaitAsync();
            try
            {
                lock (_historyLock)
                {
                    if (!HasLoaded && string.Equals(Path.GetFullPath(filePath), Path.GetFullPath(SaveFilePath), StringComparison.OrdinalIgnoreCase))
                        throw new IOException(ResourceService.Current["MaterialChart_OriginalProtected"]);
                }
                await SaveExportCoreAsync(directoryPath, filePath, senkaData);
            }
            finally
            {
                _writeSemaphore.Release();
            }

            onSuccess?.Invoke();
        }

        private async Task SaveCoreAsync(string directoryPath, string filePath)
        {
            if (!Directory.Exists(directoryPath))
                Directory.CreateDirectory(directoryPath);

            var snapshot = GetHistoryListSnapshot();
            var temporaryFilePath = filePath + $".{Guid.NewGuid():N}.tmp";

            try
            {
                await Task.Run(() =>
                {
                    using (var stream = new FileStream(temporaryFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (var writer = XmlDictionaryWriter.CreateBinaryWriter(stream))
                    {
                        serializer.WriteObject(writer, snapshot);
                    }
                });

                if (File.Exists(filePath))
                    File.Replace(temporaryFilePath, filePath, null);
                else
                    File.Move(temporaryFilePath, filePath);
            }
            finally
            {
                if (File.Exists(temporaryFilePath))
                    File.Delete(temporaryFilePath);
            }
        }

        private async Task SaveExportCoreAsync(string directoryPath, string filePath,
            IReadOnlyList<SenkaDataPoint> senkaData)
        {
            if (!Directory.Exists(directoryPath))
                Directory.CreateDirectory(directoryPath);

            var snapshot = new MaterialChartExportData
            {
                Version = 1,
                Materials = GetHistoryListSnapshot(),
                Senka = senkaData.Select(point => new ExportSenkaDataPoint
                {
                    Time = point.Time,
                    Value = point.Value,
                }).ToList(),
            };
            var temporaryFilePath = filePath + $".{Guid.NewGuid():N}.tmp";

            try
            {
                await Task.Run(() =>
                {
                    using var stream = new FileStream(temporaryFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    stream.Write(exportFileMagic, 0, exportFileMagic.Length);
                    using var writer = XmlDictionaryWriter.CreateBinaryWriter(stream);
                    exportSerializer.WriteObject(writer, snapshot);
                });

                if (File.Exists(filePath))
                    File.Replace(temporaryFilePath, filePath, null);
                else
                    File.Move(temporaryFilePath, filePath);
            }
            finally
            {
                if (File.Exists(temporaryFilePath))
                    File.Delete(temporaryFilePath);
            }
        }

        public async Task ExportAsCsvAsync(string filePath, IReadOnlyList<SenkaDataPoint> senkaData)
        {
            try
            {
                var resolvedPath = ResolveAndValidatePath(filePath);
                filePath = resolvedPath;

                var directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var materialData = GetHistoryListSnapshot();
                var rowCount = Math.Max(materialData.Count, senkaData.Count);
                using (var writer = new StreamWriter(filePath, false, Encoding.UTF8))
                {
                    await writer.WriteLineAsync("資材時刻,燃料,弾薬,鋼材,ボーキサイト,高速修復材,開発資材,高速建造材,改修資材,戦果時刻,戦果");

                    for (var i = 0; i < rowCount; i++)
                    {
                        var fields = new string[11];
                        Array.Fill(fields, string.Empty);
                        if (i < materialData.Count)
                        {
                            var pair = materialData[i];
                            fields[0] = QuoteCsvField(pair.DateTime.ToString(CultureInfo.CurrentCulture));
                            fields[1] = pair.Fuel.ToString(CultureInfo.InvariantCulture);
                            fields[2] = pair.Ammunition.ToString(CultureInfo.InvariantCulture);
                            fields[3] = pair.Steel.ToString(CultureInfo.InvariantCulture);
                            fields[4] = pair.Bauxite.ToString(CultureInfo.InvariantCulture);
                            fields[5] = pair.RepairTool.ToString(CultureInfo.InvariantCulture);
                            fields[6] = pair.DevelopmentTool.ToString(CultureInfo.InvariantCulture);
                            fields[7] = pair.InstantBuildTool.ToString(CultureInfo.InvariantCulture);
                            fields[8] = pair.ImprovementTool.ToString(CultureInfo.InvariantCulture);
                        }
                        if (i < senkaData.Count)
                        {
                            var point = senkaData[i];
                            fields[9] = QuoteCsvField(point.Time.ToString(CultureInfo.CurrentCulture));
                            fields[10] = point.Value.ToString("R", CultureInfo.InvariantCulture);
                        }

                        await writer.WriteLineAsync(string.Join(",", fields));
                    }
                }

                plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                    "MaterialChartPlugin.CsvExportCompleted", ResourceService.Current["MaterialChart_ExportComplete"],
                    string.Format(ResourceService.Current["MaterialChart_ExportSuccess"], filePath))
                {
                    Activated = () =>
                    {
                        OpenFolderAndSelectFile(filePath);
                    }
                });
            }
            catch (ArgumentException ex)
            {
                plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                    "MaterialChartPlugin.ExportFailed", ResourceService.Current["MaterialChart_ExportFailed"],
                    string.Format(ResourceService.Current["MaterialChart_InvalidPathDetail"], ex.Message)));
                System.Diagnostics.Debug.WriteLine(ex);
            }
            catch (IOException ex)
            {
                plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                    "MaterialChartPlugin.ExportFailed", ResourceService.Current["MaterialChart_ExportFailed"],
                    ResourceService.Current["MaterialChart_ExportPermissionFailed"]));
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        private static string QuoteCsvField(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";

        public async Task ImportAsync(string filePath)
        {
            await LoadAsync(filePath, isImport: true);
        }

        public async Task ExportAsync(string filePath, IReadOnlyList<SenkaDataPoint> senkaData)
        {
            try
            {
                var resolvedPath = ResolveAndValidatePath(filePath);
                filePath = resolvedPath;

                await SaveAsync(
                    Path.GetDirectoryName(filePath) ?? "",
                    filePath,
                    senkaData,
                    () => plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                        "MaterialChartPlugin.ExportComplete", ResourceService.Current["MaterialChart_ExportComplete"],
                        string.Format(ResourceService.Current["MaterialChart_ExportSuccess"], filePath))
                    {
                        Activated = () =>
                        {
                            OpenFolderAndSelectFile(filePath);
                        }
                    })
                );
            }
            catch (ArgumentException ex)
            {
                plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                    "MaterialChartPlugin.ExportFailed", ResourceService.Current["MaterialChart_ExportFailed"],
                    string.Format(ResourceService.Current["MaterialChart_InvalidPathDetail"], ex.Message)));
                System.Diagnostics.Debug.WriteLine(ex);
            }
            catch (IOException ex)
            {
                plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                    "MaterialChartPlugin.ExportFailed", ResourceService.Current["MaterialChart_ExportFailed"],
                    string.Format(ResourceService.Current["MaterialChart_ExportFailedDetail"], ex.Message)));
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        /// <summary>
        /// エクスプローラーで指定ファイルを選択した状態で開きます。
        /// パスに含まれる引用符を除去してから引数に渡すことで引数インジェクションを防ぎます。
        /// </summary>
        private static void OpenFolderAndSelectFile(string filePath)
        {
            // Windows のパス仕様上 " は使用不可だが、念のため除去する
            var safePath = filePath.Replace("\"", "");
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "EXPLORER.EXE",
                Arguments = $"/select,\"{safePath}\"",
                UseShellExecute = true,
            };
            System.Diagnostics.Process.Start(startInfo);
        }

        /// <summary>
        /// 指定されたファイルパスを正規化し、危険な書き込み先でないことを検証します。
        /// </summary>
        /// <param name="filePath">検証するファイルパス</param>
        /// <returns>正規化済みの絶対パス</returns>
        /// <exception cref="ArgumentException">パスが無効または危険な書き込み先の場合</exception>
        private static string ResolveAndValidatePath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException(ResourceService.Current["MaterialChart_EmptyPath"], nameof(filePath));

            // Path.GetFullPath で ../../../ 等のトラバーサルを解決する
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(filePath);
            }
            catch (Exception ex)
            {
                throw new ArgumentException(string.Format(ResourceService.Current["MaterialChart_BadPath"], filePath), nameof(filePath), ex);
            }

            // Windows の特殊フォルダ（System32 等）への書き込みを拒否する
            var blockedRoots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                Environment.GetFolderPath(Environment.SpecialFolder.SystemX86),
            };

            foreach (var blocked in blockedRoots)
            {
                if (!string.IsNullOrEmpty(blocked) &&
                    fullPath.StartsWith(blocked, StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException(string.Format(ResourceService.Current["MaterialChart_BlockedPath"], fullPath), nameof(filePath));
                }
            }

            return fullPath;
        }

        public void Dispose()
        {
            lock (_historyLock)
            {
                if (_isDisposed) return;
                _isDisposed = true;
                HasLoaded = false;
            }
        }

        public bool AddHistory(TimeMaterialsPair data)
        {
            lock (_historyLock)
            {
                if (_isDisposed || !HasLoaded || History is null) return false;
                History.Add(data);
                return true;
            }
        }

        private void SetHistory(IEnumerable<TimeMaterialsPair> data)
        {
            lock (_historyLock)
            {
                if (_isDisposed) return;

                if (History is null)
                {
                    History = new ObservableCollection<TimeMaterialsPair>(data);
                    return;
                }

                History.Clear();
                foreach (var item in data)
                    History.Add(item);
            }
        }

        public TimeMaterialsPair[] GetHistorySnapshot()
        {
            lock (_historyLock)
                return History?.ToArray() ?? Array.Empty<TimeMaterialsPair>();
        }

        public TimeMaterialsPair GetLatestHistoryEntry()
        {
            lock (_historyLock)
                return History is { Count: > 0 } ? History[^1] : null;
        }

        private List<TimeMaterialsPair> GetHistoryListSnapshot()
        {
            lock (_historyLock)
                return History?.ToList() ?? new List<TimeMaterialsPair>();
        }
    }
}

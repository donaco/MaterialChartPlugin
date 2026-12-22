using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.Serialization;
using System.Threading;
using System.Xml;
using CommunityToolkit.Mvvm.ComponentModel;
using Grabacr07.KanColleViewer.Controls.Globalization;
using Grabacr07.KanColleWrapper;

namespace MaterialChartPlugin.Models
{
    public class MaterialLog : ObservableObject, IDisposable
    {
        static readonly string localDirectoryPath = Settings.SettingsProviders.DataDirectoryPath;

        public static readonly string ExportDirectoryPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "MaterialChartPlugin");

        static readonly string saveFileName = "materiallog.dat";

        static string SaveFilePath => Path.Combine(localDirectoryPath, saveFileName);

        private MaterialChartPlugin plugin;

        private readonly object _historyLock = new();

        private readonly SemaphoreSlim _writeSemaphore = new(1, 1);

        private bool _isDisposed = false;

        private static readonly DataContractSerializer serializer =
            new DataContractSerializer(typeof(List<TimeMaterialsPair>));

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
                try
                {
                    list = await Task.Run(() =>
                    {
                        using var stream = File.OpenRead(filePath);
                        using var reader = XmlDictionaryReader.CreateBinaryReader(stream, CreateReaderQuotas());
                        return (List<TimeMaterialsPair>)serializer.ReadObject(reader)
                            ?? throw new SerializationException(ResourceService.Current["MaterialChart_EmptyHistory"]);
                    });
                    if (isImport)
                    {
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

        private async Task SaveAsync(string directoryPath, string filePath, Action onSuccess)
        {
            await _writeSemaphore.WaitAsync();
            try
            {
                lock (_historyLock)
                {
                    if (!HasLoaded && string.Equals(Path.GetFullPath(filePath), Path.GetFullPath(SaveFilePath), StringComparison.OrdinalIgnoreCase))
                        throw new IOException(ResourceService.Current["MaterialChart_OriginalProtected"]);
                }
                await SaveCoreAsync(directoryPath, filePath);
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

        public async Task ExportAsCsvAsync()
        {
            var csvFileName = CreateCsvFileName(DateTime.Now);
            var csvFilePath = Path.Combine(ExportDirectoryPath, csvFileName);

            try
            {
                if (!Directory.Exists(ExportDirectoryPath))
                {
                    Directory.CreateDirectory(ExportDirectoryPath);
                }

                using (var writer = new StreamWriter(csvFilePath, false, Encoding.UTF8))
                {
                    await writer.WriteLineAsync("時刻,燃料,弾薬,鋼材,ボーキサイト,高速修復材,開発資材,高速建造材,改修資材");

                    foreach (var pair in GetHistoryListSnapshot())
                    {
                        await writer.WriteLineAsync($"{pair.DateTime},{pair.Fuel},{pair.Ammunition},{pair.Steel},{pair.Bauxite},{pair.RepairTool},{pair.DevelopmentTool},{pair.InstantBuildTool},{pair.ImprovementTool}");
                    }
                }

                plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                    "MaterialChartPlugin.CsvExportCompleted", ResourceService.Current["MaterialChart_ExportComplete"],
                    string.Format(ResourceService.Current["MaterialChart_ExportSuccess"], csvFilePath))
                {
                    Activated = () =>
                    {
                        OpenFolderAndSelectFile(csvFilePath);
                    }
                });
            }
            catch (IOException ex)
            {
                plugin.InvokeNotifyRequested(new Grabacr07.KanColleViewer.Composition.NotifyEventArgs(
                    "MaterialChartPlugin.ExportFailed", ResourceService.Current["MaterialChart_ExportFailed"],
                    ResourceService.Current["MaterialChart_ExportPermissionFailed"]));
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        public async Task ExportAsCsvAsync(string filePath)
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

                using (var writer = new StreamWriter(filePath, false, Encoding.UTF8))
                {
                    await writer.WriteLineAsync("時刻,燃料,弾薬,鋼材,ボーキサイト,高速修復材,開発資材,高速建造材,改修資材");

                foreach (var pair in GetHistoryListSnapshot())
                    {
                        await writer.WriteLineAsync($"{pair.DateTime},{pair.Fuel},{pair.Ammunition},{pair.Steel},{pair.Bauxite},{pair.RepairTool},{pair.DevelopmentTool},{pair.InstantBuildTool},{pair.ImprovementTool}");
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

        public async Task ImportAsync(string filePath)
        {
            await LoadAsync(filePath, isImport: true);
        }

        public async Task ExportAsync(string filePath)
        {
            try
            {
                var resolvedPath = ResolveAndValidatePath(filePath);
                filePath = resolvedPath;

                await SaveAsync(
                    Path.GetDirectoryName(filePath) ?? "",
                    filePath,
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

        private string CreateCsvFileName(DateTime dateTime)
        {
            return $"MaterialChartPlugin-{dateTime.ToString("yyMMdd-HHmmssff")}.csv";
        }

        private string CreateExportedFileName(DateTime dateTime)
        {
            return $"MaterialChartPlugin-BackUp-{dateTime.ToString("yyMMdd-HHmmssff")}.dat";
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

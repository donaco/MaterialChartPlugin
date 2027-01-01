using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reactive.Disposables;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Grabacr07.KanColleViewer.Composition;
using MaterialChartPlugin.Globalization;
using MaterialChartPlugin.Models;
using MaterialChartPlugin.Models.Settings;
using MaterialChartPlugin.Models.Utilities;
using System.Reactive.Linq;
using System.Windows;
using Microsoft.Win32;

namespace MaterialChartPlugin.ViewModels
{
    /// <summary>
    /// Livet ViewModelCommand の代替
    /// </summary>
    public class ViewModelCommand : ICommand
    {
        private readonly Action _execute;
        private readonly Func<bool> _canExecute;

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public ViewModelCommand(Action execute) : this(execute, null) { }

        public ViewModelCommand(Action execute, Func<bool> canExecute)
        {
            this._execute = execute ?? throw new ArgumentNullException(nameof(execute));
            this._canExecute = canExecute;
        }

        public bool CanExecute(object parameter) => this._canExecute?.Invoke() ?? true;

        public void Execute(object parameter) => this._execute();
    }

    public class ViewModelCommand<T> : ICommand
    {
        private readonly Action<T> _execute;
        private readonly Func<T, bool> _canExecute;

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public ViewModelCommand(Action<T> execute) : this(execute, null) { }

        public ViewModelCommand(Action<T> execute, Func<T, bool> canExecute)
        {
            this._execute = execute ?? throw new ArgumentNullException(nameof(execute));
            this._canExecute = canExecute;
        }

        public bool CanExecute(object parameter)
        {
            if (parameter is T t) return this._canExecute?.Invoke(t) ?? true;
            if (parameter == null && !typeof(T).IsValueType) return this._canExecute?.Invoke(default) ?? true;
            return false;
        }

        public void Execute(object parameter)
        {
            if (parameter is T t) this._execute(t);
            else if (parameter == null && !typeof(T).IsValueType) this._execute(default);
        }
    }

    public class ToolViewModel : ObservableObject, IDisposable
    {
        private MaterialChartPlugin plugin;
        private readonly ISenkaProvider senkaProvider;

        public MaterialManager materialManager { get; }

        public int Fuel => materialManager.Fuel;

        public int Ammunition => materialManager.Ammunition;

        public int Steel => materialManager.Steel;

        public int Bauxite => materialManager.Bauxite;

        public int RepairTool => materialManager.RepairTool;

		public int InstantBuildTool => materialManager.InstantBuildTool;

		public int StorableLimit => materialManager.StorableMaterialLimit;

		public string Senka
		{
			get { return field; }
			private set
			{
				if (field == value) return;
				field = value;
				this.OnPropertyChanged();
			}
		} = "—";

		public long? SenkaValue => senkaProvider.CurrentSenka;

		public bool SupportsFractionalSenkaCorrections => senkaProvider is ISenkaFractionalCorrectionProvider;

		public bool SetCurrentSenka(decimal value, int? special, int? carry)
		{
			if (senkaProvider is ISenkaFractionalCorrectionProvider fractionalProvider)
				return fractionalProvider.SetCurrentSenka(value, special, carry);
			if (value > 9999 || value != decimal.Truncate(value) || special.HasValue || carry.HasValue)
				throw new InvalidOperationException(ResourceService.Current["MaterialChart_SenkaNotReady"]);
			return senkaProvider.SetCurrentSenka((int)value);
		}

		public ObservableCollection<ChartPoint> SenkaSeries
		{
			get { return field; }
			private set
			{
				if (field == value) return;
				field = value;
				this.OnPropertyChanged();
			}
		} = new ObservableCollection<ChartPoint>();

		#region IsPopupMode変更通知プロパティ
        public bool IsPopupMode
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        }
        #endregion

        #region IsTopMost変更通知プロパティ
        public bool IsTopMost
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        }
        #endregion

        #region FuelSeries変更通知プロパティ
        public ObservableCollection<ChartPoint> FuelSeries
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        } = new ObservableCollection<ChartPoint>();
        #endregion

        #region AmmunitionSeries変更通知プロパティ
        public ObservableCollection<ChartPoint> AmmunitionSeries
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        } = new ObservableCollection<ChartPoint>();
        #endregion

        #region SteelSeries変更通知プロパティ
        public ObservableCollection<ChartPoint> SteelSeries
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        } = new ObservableCollection<ChartPoint>();
        #endregion

        #region BauxiteSeries変更通知プロパティ
        public ObservableCollection<ChartPoint> BauxiteSeries
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        } = new ObservableCollection<ChartPoint>();
        #endregion


        #region RepairToolSeries変更通知プロパティ
        public ObservableCollection<ChartPoint> RepairToolSeries
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        } = new ObservableCollection<ChartPoint>();
        #endregion

        #region InstantBuildToolSeries変更通知プロパティ
        public ObservableCollection<ChartPoint> InstantBuildToolSeries
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        } = new ObservableCollection<ChartPoint>();
        #endregion

        #region StorableLimitSeries変更通知プロパティ
        public ObservableCollection<ChartPoint> StorableLimitSeries
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        }
        #endregion

        #region XMin変更通知プロパティ
        public DateTime XMin
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        } = DateTime.Now - TimeSpan.FromDays(1);
        #endregion

        #region XMax変更通知プロパティ
        public DateTime XMax
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        } = DateTime.Now;
        #endregion

        #region YMax1変更通知プロパティ
        public double YMax1
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        } = 1000;
        #endregion

        #region YMax2変更通知プロパティ
        public double YMax2
        {
            get
            { return field; }
            set
            {
                if (field == value)
                    return;
                field = value;
                this.OnPropertyChanged();
            }
        } = 100;
        #endregion

        public DisplayedPeriod DisplayedPeriod => ChartSettings.DisplayedPeriod.Value;

        public IReadOnlyCollection<DisplayViewModel<DisplayedPeriod>> DisplayedPeriods { get; }

        int mostMaterial = 0;

        int mostRepairTool = 0;

        private readonly CompositeDisposable disposables = new CompositeDisposable();
        private static readonly TimeZoneInfo JapanTime = TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time");
        private static readonly TimeSpan MaxSenkaTimerInterval = TimeSpan.FromDays(20);
        private DispatcherTimer _senkaCutoffTimer;
        private DateTimeOffset _nextSenkaCutoff;
        private bool _isDisposed;

        private IDisposable _displayedPeriodSubscription;

        private IDisposable _logChangedSubscription;

        private IDisposable _managerChangedSubscription;

        public ICommand OpenPopupWindowCommand { get; private set; }
        public ICommand ImportMaterialDataCommand { get; private set; }
        public ICommand ExportMaterialDataCommand { get; private set; }

        public ICommand ToggleFuelCommand { get; private set; }
        public ICommand ToggleAmmunitionCommand { get; private set; }
        public ICommand ToggleSteelCommand { get; private set; }
        public ICommand ToggleBauxiteCommand { get; private set; }
        public ICommand ToggleRepairToolCommand { get; private set; }
        public ICommand ToggleInstantBuildToolCommand { get; private set; }
        public ICommand ToggleStorableLimitCommand { get; private set; }
        public ICommand ToggleSenkaCommand { get; private set; }

        public bool ShowFuel => ChartSettings.ShowFuel.Value;
        public bool ShowAmmunition => ChartSettings.ShowAmmunition.Value;
        public bool ShowSteel => ChartSettings.ShowSteel.Value;
        public bool ShowBauxite => ChartSettings.ShowBauxite.Value;
        public bool ShowRepairTool => ChartSettings.ShowRepairTool.Value;
        public bool ShowInstantBuildTool => ChartSettings.ShowInstantBuildTool.Value;
        public bool ShowStorableLimit => ChartSettings.ShowStorableLimit.Value;
        public bool ShowSenka => ChartSettings.ShowSenka.Value;

        public Visibility FuelSeriesVisibility => ShowFuel ? Visibility.Visible : Visibility.Collapsed;
        public Visibility AmmunitionSeriesVisibility => ShowAmmunition ? Visibility.Visible : Visibility.Collapsed;
        public Visibility SteelSeriesVisibility => ShowSteel ? Visibility.Visible : Visibility.Collapsed;
        public Visibility BauxiteSeriesVisibility => ShowBauxite ? Visibility.Visible : Visibility.Collapsed;
        public Visibility RepairToolSeriesVisibility => ShowRepairTool ? Visibility.Visible : Visibility.Collapsed;
        public Visibility InstantBuildToolSeriesVisibility => ShowInstantBuildTool ? Visibility.Visible : Visibility.Collapsed;
        public Visibility StorableLimitSeriesVisibility => ShowStorableLimit ? Visibility.Visible : Visibility.Collapsed;
        public Visibility SenkaSeriesVisibility => ShowSenka ? Visibility.Visible : Visibility.Collapsed;

        public ToolViewModel(MaterialChartPlugin plugin, ISenkaProvider senkaProvider)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("ToolViewModel: Constructor started");

                this.plugin = plugin;
                this.senkaProvider = senkaProvider ?? throw new ArgumentNullException(nameof(senkaProvider));

                this.materialManager = new MaterialManager(plugin);

                this.DisplayedPeriods = new List<DisplayViewModel<DisplayedPeriod>>()
                {
                    DisplayViewModel.Create(DisplayedPeriod.OneDay, ResourceService.Current["MaterialChart_OneDay"]),
                    DisplayViewModel.Create(DisplayedPeriod.OneWeek, ResourceService.Current["MaterialChart_OneWeek"]),
                    DisplayViewModel.Create(DisplayedPeriod.OneMonth, ResourceService.Current["MaterialChart_OneMonth"]),
                    DisplayViewModel.Create(DisplayedPeriod.ThreeMonths, ResourceService.Current["MaterialChart_ThreeMonths"]),
                    DisplayViewModel.Create(DisplayedPeriod.OneYear, ResourceService.Current["MaterialChart_OneYear"]),
                    DisplayViewModel.Create(DisplayedPeriod.ThreeYears, ResourceService.Current["MaterialChart_ThreeYears"])
                };
                PropertyChangedEventManager.AddHandler(ResourceService.Current, this.OnCultureChanged, "Item[]");

                OpenPopupWindowCommand = new ViewModelCommand(OpenPopupWindow);
                ImportMaterialDataCommand = new ViewModelCommand(async () => await ImportMaterialData());
                ExportMaterialDataCommand = new ViewModelCommand(async () => await ExportMaterialData());

                ToggleFuelCommand = new ViewModelCommand(() => ToggleSeriesVisibility(ChartSettings.ShowFuel, nameof(ShowFuel), nameof(FuelSeriesVisibility)));
                ToggleAmmunitionCommand = new ViewModelCommand(() => ToggleSeriesVisibility(ChartSettings.ShowAmmunition, nameof(ShowAmmunition), nameof(AmmunitionSeriesVisibility)));
                ToggleSteelCommand = new ViewModelCommand(() => ToggleSeriesVisibility(ChartSettings.ShowSteel, nameof(ShowSteel), nameof(SteelSeriesVisibility)));
                ToggleBauxiteCommand = new ViewModelCommand(() => ToggleSeriesVisibility(ChartSettings.ShowBauxite, nameof(ShowBauxite), nameof(BauxiteSeriesVisibility)));
                ToggleRepairToolCommand = new ViewModelCommand(() => ToggleSeriesVisibility(ChartSettings.ShowRepairTool, nameof(ShowRepairTool), nameof(RepairToolSeriesVisibility)));
                ToggleInstantBuildToolCommand = new ViewModelCommand(() => ToggleSeriesVisibility(ChartSettings.ShowInstantBuildTool, nameof(ShowInstantBuildTool), nameof(InstantBuildToolSeriesVisibility)));
                ToggleStorableLimitCommand = new ViewModelCommand(() => ToggleSeriesVisibility(ChartSettings.ShowStorableLimit, nameof(ShowStorableLimit), nameof(StorableLimitSeriesVisibility)));
                ToggleSenkaCommand = new ViewModelCommand(() => ToggleSeriesVisibility(ChartSettings.ShowSenka, nameof(ShowSenka), nameof(SenkaSeriesVisibility)));

                System.Diagnostics.Debug.WriteLine("ToolViewModel: Constructor completed");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ToolViewModel constructor failed: {ex}");
                throw;
            }
        }

        private void OnCultureChanged(object sender, PropertyChangedEventArgs e)
        {
            foreach (var period in this.DisplayedPeriods)
            {
                var key = period.Value switch
                {
                    DisplayedPeriod.OneDay => "MaterialChart_OneDay",
                    DisplayedPeriod.OneWeek => "MaterialChart_OneWeek",
                    DisplayedPeriod.OneMonth => "MaterialChart_OneMonth",
                    DisplayedPeriod.ThreeMonths => "MaterialChart_ThreeMonths",
                    DisplayedPeriod.OneYear => "MaterialChart_OneYear",
                    DisplayedPeriod.ThreeYears => "MaterialChart_ThreeYears",
                    _ => throw new ArgumentOutOfRangeException(nameof(period.Value)),
                };
                period.Display = ResourceService.Current[key];
            }
        }

        public async Task InitializeAsync()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("ToolViewModel: Initialize started");

                await materialManager.Initialize();

                var history = materialManager.Log.History;

                // データ初期読み込み
                _logChangedSubscription = Observable.FromEvent<PropertyChangedEventHandler, PropertyChangedEventArgs>(
                    h => (s, e) => h(e),
                    h => materialManager.Log.PropertyChanged += h,
                    h => materialManager.Log.PropertyChanged -= h)
                    .Where(e => e.PropertyName == nameof(materialManager.Log.HasLoaded))
                    .Subscribe(_ =>
                    {
                        if (materialManager.Log.HasLoaded)
                            RefleshData();
                    });
                disposables.Add(_logChangedSubscription);

                // 資材データの通知設定
                _managerChangedSubscription = Observable.FromEvent<PropertyChangedEventHandler, PropertyChangedEventArgs>(
                    h => (s, e) => h(e),
                    h => materialManager.PropertyChanged += h,
                    h => materialManager.PropertyChanged -= h)
                    .Subscribe(e => InvokeOnUiThread(() => HandleManagerPropertyChanged(e)));
                disposables.Add(_managerChangedSubscription);
                disposables.Add(materialManager);
                senkaProvider.SenkaChanged += OnSenkaChanged;
                disposables.Add(Disposable.Create(() => senkaProvider.SenkaChanged -= OnSenkaChanged));
                InvokeOnUiThread(() =>
                {
                    if (_isDisposed) return;
                    if (materialManager.IsAvailable) RefleshData();
                    RefreshSenka();
                    StartSenkaCutoffTimer();
                });

                // データ更新設定
                disposables.Add(Observable.FromEvent<NotifyCollectionChangedEventHandler, NotifyCollectionChangedEventArgs>
                    (h => (sender, e) => h(e), h => history.CollectionChanged += h, h => history.CollectionChanged -= h)
                    .Where(_ => materialManager.Log.HasLoaded)
                    .Throttle(TimeSpan.FromMilliseconds(10))
                    .Subscribe(_ => InvokeOnUiThread(() =>
                    {
                        var latest = materialManager.Log.GetLatestHistoryEntry();
                        if (latest is not null)
                            UpdateData(latest);
                    })));
                    
                System.Diagnostics.Debug.WriteLine("ToolViewModel: Initialize completed");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ToolViewModel Initialize failed: {ex}");
                throw; // Taskに例外を乗せて呼び元に伝播する
            }
        }

        private void HandleManagerPropertyChanged(PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(materialManager.Fuel)) this.OnPropertyChanged(nameof(Fuel));
            else if (e.PropertyName == nameof(materialManager.Ammunition)) this.OnPropertyChanged(nameof(Ammunition));
            else if (e.PropertyName == nameof(materialManager.Steel)) this.OnPropertyChanged(nameof(Steel));
            else if (e.PropertyName == nameof(materialManager.Bauxite)) this.OnPropertyChanged(nameof(Bauxite));
            else if (e.PropertyName == nameof(materialManager.RepairTool)) this.OnPropertyChanged(nameof(RepairTool));
            else if (e.PropertyName == nameof(materialManager.InstantBuildTool)) this.OnPropertyChanged(nameof(InstantBuildTool));
            else if (e.PropertyName == nameof(materialManager.IsAvailable))
            {
                _displayedPeriodSubscription?.Dispose();
                _displayedPeriodSubscription = ChartSettings.DisplayedPeriod.Subscribe(_ => InvokeOnUiThread(() =>
                {
                    RefleshData();
                    RefreshSenka();
                    this.OnPropertyChanged(nameof(DisplayedPeriod));
                }));
            }
            else if (e.PropertyName == nameof(materialManager.StorableMaterialLimit))
            {
                this.OnPropertyChanged(nameof(StorableLimit));
            }
        }

        /// <summary>
        /// ポップアップウィンドウを開きます。
        /// </summary>
        public void OpenPopupWindow()
        {
            var window = new Views.MaterialWindow
            {
                DataContext = this,
            };
            IsPopupMode = true;
            EventHandler onClosed = null;
            onClosed = (s, e) =>
            {
                IsPopupMode = false;
                window.Closed -= onClosed;
            };
            window.Closed += onClosed;
            window.Show();
        }

        /// <summary>
        /// グラフに新しいデータを追加します。
        /// </summary>
        /// <param name="newData"></param>
        public void UpdateData(TimeMaterialsPair newData)
        {
            InvokeOnUiThread(() =>
            {
                SetXAxis(newData);
                SetMaterialYAxis(Math.Max(this.mostMaterial, newData.MostMaterial));
                SetRepairToolYAxis(Math.Max(this.mostRepairTool, Math.Max(newData.RepairTool, newData.InstantBuildTool)));
                AddChartData(newData);
                RefreshSenka();
            });
        }

        private void OnSenkaChanged(object sender, EventArgs e)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess()) RefreshSenka();
            else dispatcher.BeginInvoke(new Action(RefreshSenka));
        }

        private void StartSenkaCutoffTimer()
        {
            _senkaCutoffTimer = new DispatcherTimer(DispatcherPriority.Background);
            _senkaCutoffTimer.Tick += OnSenkaCutoffTimerTick;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.TimeChanged += OnSystemTimeChanged;
            ScheduleSenkaCutoff(DateTimeOffset.UtcNow);
        }

        private void ScheduleSenkaCutoff(DateTimeOffset now)
        {
            var japanNow = TimeZoneInfo.ConvertTime(now, JapanTime);
            var month = new DateTime(japanNow.Year, japanNow.Month, 1);
            var cutoff = month.AddMonths(1).AddDays(-1).AddHours(22);
            var nextCutoff = new DateTimeOffset(cutoff, JapanTime.GetUtcOffset(cutoff));
            if (nextCutoff <= now)
            {
                cutoff = month.AddMonths(2).AddDays(-1).AddHours(22);
                nextCutoff = new DateTimeOffset(cutoff, JapanTime.GetUtcOffset(cutoff));
            }

            _nextSenkaCutoff = nextCutoff;
            var remaining = nextCutoff - now;
            // DispatcherTimer の最大待機時間は約24日なので、長い場合は分割します。
            _senkaCutoffTimer.Interval = remaining > MaxSenkaTimerInterval ? MaxSenkaTimerInterval
                : remaining < TimeSpan.FromMilliseconds(1) ? TimeSpan.FromMilliseconds(1) : remaining;
            _senkaCutoffTimer.Start();
        }

        private void OnSenkaCutoffTimerTick(object sender, EventArgs e)
        {
            _senkaCutoffTimer.Stop();
            var now = DateTimeOffset.UtcNow;
            if (now >= _nextSenkaCutoff) RefreshSenka();
            ScheduleSenkaCutoff(now);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) QueueSenkaClockRefresh();
        }

        private void OnSystemTimeChanged(object sender, EventArgs e) => QueueSenkaClockRefresh();

        private void QueueSenkaClockRefresh()
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted) return;
            dispatcher.BeginInvoke(new Action(() =>
            {
                if (_isDisposed) return;
                _senkaCutoffTimer.Stop();
                RefreshSenka();
                ScheduleSenkaCutoff(DateTimeOffset.UtcNow);
            }));
        }

        private void RefreshSenka()
        {
            var now = DateTimeOffset.Now;
			var period = ChartSettings.DisplayedPeriod.Value.ToTimeSpan();
			var points = senkaProvider.GetSenkaSeries(now, period);
			UpdateSenkaSeries(points, period);
			var currentSenka = SenkaValue;
			Senka = currentSenka.HasValue
				? SenkaDisplay.Round(points.Count > 0 ? points[points.Count - 1].Value : currentSenka.Value).ToString("N2")
				: "—";
			XMin = now.LocalDateTime - period;
			XMax = now.LocalDateTime;
            SetRepairToolYAxis(mostRepairTool);
        }

		private TimeSpan _senkaPeriod;

		private void UpdateSenkaSeries(IReadOnlyList<SenkaDataPoint> points, TimeSpan period)
		{
			var same = 0;
			if (period == _senkaPeriod && points.Count > 0)
			{
				// 表示期間から外れた古い点を消す
				while (SenkaSeries.Count > 0 && SenkaSeries[0].X < points[0].Time)
					SenkaSeries.RemoveAt(0);

				while (same < SenkaSeries.Count && same < points.Count
					&& SenkaSeries[same].X == points[same].Time && SenkaSeries[same].Y == points[same].Value)
					same++;
			}

			// 期間の切り替えや大きな変化の時は、まるごと作り直す
			if (same == 0 || SenkaSeries.Count - same + points.Count - same > 20)
			{
				_senkaPeriod = period;
				SenkaSeries = new ObservableCollection<ChartPoint>(points.Select(p => new ChartPoint(p.Time, p.Value)));
				return;
			}

			// 変わった点だけを入れ替える
			while (SenkaSeries.Count > same)
				SenkaSeries.RemoveAt(SenkaSeries.Count - 1);
			foreach (var p in points.Skip(same))
				SenkaSeries.Add(new ChartPoint(p.Time, p.Value));
		}

		/// <summary>
		/// グラフのデータをリフレッシュします。
		/// </summary>
		public void RefleshData()
        {
            var period = ChartSettings.DisplayedPeriod.Value;
            var neededData = materialManager.Log.GetHistorySnapshot()
                .Within(period)
                .ThinOut(period)
                .ToArray();

            // 描画すべきデータがなかったら何もしない
            if (neededData.Length == 0)
                return;

            var mostMaterial = neededData.Max(p => p.MostMaterial);
            var mostRepairTool = neededData.Max(p => Math.Max(p.RepairTool, p.InstantBuildTool));

            InvokeOnUiThread(() =>
            {
                SetXAxis(neededData[neededData.Length - 1]);
                SetMaterialYAxis(mostMaterial);
                SetRepairToolYAxis(mostRepairTool);
                RefleshChartData(neededData);
            });
        }

        private void AddChartData(TimeMaterialsPair data)
        {
            FuelSeries.Add(new ChartPoint(data.DateTime, data.Fuel));
            AmmunitionSeries.Add(new ChartPoint(data.DateTime, data.Ammunition));
            SteelSeries.Add(new ChartPoint(data.DateTime, data.Steel));
            BauxiteSeries.Add(new ChartPoint(data.DateTime, data.Bauxite));
            RepairToolSeries.Add(new ChartPoint(data.DateTime, data.RepairTool));
            InstantBuildToolSeries.Add(new ChartPoint(data.DateTime, data.InstantBuildTool));

            var currentDateTime = data.DateTime;

            var storableLimit = new ObservableCollection<ChartPoint>();
            storableLimit.Add(new ChartPoint(currentDateTime - ChartSettings.DisplayedPeriod.Value.ToTimeSpan(),
                materialManager.StorableMaterialLimit));
            storableLimit.Add(new ChartPoint(currentDateTime, materialManager.StorableMaterialLimit));
            this.StorableLimitSeries = storableLimit;
        }

        /// <summary>
        /// チャートにバインディングされたObservableCollectionのデータをリフレッシュします。
        /// </summary>
        /// <param name="neededData"></param>
        private void RefleshChartData(TimeMaterialsPair[] neededData)
        {
            // 点ごとの追加通知によるアニメーション待ち行列の増加を避けます。
            FuelSeries = new ObservableCollection<ChartPoint>(neededData.Select(data => new ChartPoint(data.DateTime, data.Fuel)));
            AmmunitionSeries = new ObservableCollection<ChartPoint>(neededData.Select(data => new ChartPoint(data.DateTime, data.Ammunition)));
            SteelSeries = new ObservableCollection<ChartPoint>(neededData.Select(data => new ChartPoint(data.DateTime, data.Steel)));
            BauxiteSeries = new ObservableCollection<ChartPoint>(neededData.Select(data => new ChartPoint(data.DateTime, data.Bauxite)));
            RepairToolSeries = new ObservableCollection<ChartPoint>(neededData.Select(data => new ChartPoint(data.DateTime, data.RepairTool)));
            InstantBuildToolSeries = new ObservableCollection<ChartPoint>(neededData.Select(data => new ChartPoint(data.DateTime, data.InstantBuildTool)));

            var currentDateTime = neededData[neededData.Length - 1].DateTime;

            var storableLimit = new ObservableCollection<ChartPoint>();
            storableLimit.Add(new ChartPoint(currentDateTime - ChartSettings.DisplayedPeriod.Value.ToTimeSpan(),
                materialManager.StorableMaterialLimit));
            storableLimit.Add(new ChartPoint(currentDateTime, materialManager.StorableMaterialLimit));
            this.StorableLimitSeries = storableLimit;
        }

        /// <summary>
        /// X軸の設定を行います。
        /// </summary>
        private void SetXAxis(TimeMaterialsPair newData)
        {
            // X軸
            XMin = newData.DateTime - ChartSettings.DisplayedPeriod.Value.ToTimeSpan();
            XMax = newData.DateTime;
        }

        /// <summary>
        /// 資材グラフのY軸の設定を行います。
        /// </summary>
        /// <param name="mostMaterial">最も多い資材の量</param>
        private void SetMaterialYAxis(int mostMaterial)
        {
            this.mostMaterial = Math.Max(mostMaterial, 100);
            var interval = ChartUtilities.GetInterval(0, this.mostMaterial);
            YMax1 = ChartUtilities.GetYAxisMax(this.mostMaterial, interval);
        }

        /// <summary>
        /// 高速修復材グラフのY軸の設定を行います。
        /// </summary>
        /// <param name="mostRepairTool">最も多い高速修復材の量</param>
        private void SetRepairToolYAxis(int mostRepairTool)
        {
            this.mostRepairTool = Math.Max(mostRepairTool, 10);
            var senkaMax = SenkaSeries.Count == 0 ? 0 : SenkaSeries.Max(p => p.Y);
            var maximum = Math.Max(this.mostRepairTool, (int)Math.Min(Math.Ceiling(senkaMax), 1000000000));
            var interval = ChartUtilities.GetInterval(0, maximum);
            YMax2 = ChartUtilities.GetYAxisMax(maximum, interval);
        }

        public async Task ImportMaterialData()
        {
            var fileDialog = new OpenFileDialog()
            {
                Filter = ResourceService.Current["MaterialChart_ImportFilter"],
                FilterIndex = 1,
                Title = ResourceService.Current["MaterialChart_ImportTitle"],
            };

            if (fileDialog.ShowDialog() == true)
            {
                var messageBoxResult = MessageBox.Show(ResourceService.Current["MaterialChart_ImportConfirm"], ResourceService.Current["MaterialChart_ConfirmTitle"], MessageBoxButton.OKCancel);
                if (messageBoxResult == MessageBoxResult.OK)
                {
                    await materialManager.Log.ImportAsync(fileDialog.FileName);
                }
            }
        }

        public async Task ExportMaterialData()
        {
            var fileDialog = new SaveFileDialog()
            {
                Filter = ResourceService.Current["MaterialChart_ExportFilter"],
                FilterIndex = 1,
                DefaultExt = ".dat",
                AddExtension = true,
                Title = ResourceService.Current["MaterialChart_ExportTitle"],
                FileName = $"MaterialChartPlugin-BackUp-{DateTime.Now:yyMMdd-HHmmssff}.dat",
            };

            if (fileDialog.ShowDialog() == true)
            {
                var isDataFile = fileDialog.FilterIndex == 1;
                var extension = isDataFile ? ".dat" : ".csv";
                var fileName = Path.ChangeExtension(fileDialog.FileName, extension);
                var senkaData = senkaProvider.GetSenkaSeries(
                    DateTimeOffset.Now, ChartSettings.DisplayedPeriod.Value.ToTimeSpan());

                if (isDataFile)
                    await materialManager.Log.ExportAsync(fileName, senkaData);
                else
                    await materialManager.Log.ExportAsCsvAsync(fileName, senkaData);
            }
        }

        private void ToggleSeriesVisibility(SerializableProperty<bool> setting, string showPropertyName, string visibilityPropertyName)
        {
            setting.Value = !setting.Value;
            this.OnPropertyChanged(showPropertyName);
            this.OnPropertyChanged(visibilityPropertyName);
        }

        private static void InvokeOnUiThread(Action action)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.CheckAccess())
                action();
            else
                dispatcher.Invoke(action);
        }

        public void Dispose()
        {
            InvokeOnUiThread(() =>
            {
                _isDisposed = true;
                SystemEvents.PowerModeChanged -= OnPowerModeChanged;
                SystemEvents.TimeChanged -= OnSystemTimeChanged;
                if (_senkaCutoffTimer != null)
                {
                    _senkaCutoffTimer.Stop();
                    _senkaCutoffTimer.Tick -= OnSenkaCutoffTimerTick;
                }
            });
            _displayedPeriodSubscription?.Dispose();
            _logChangedSubscription?.Dispose();
            _managerChangedSubscription?.Dispose();
            disposables.Dispose();
        }
    }
}

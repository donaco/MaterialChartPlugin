using Grabacr07.KanColleViewer.Composition;
using MaterialChartPlugin.Globalization;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MaterialChartPlugin.Views;
using MaterialChartPlugin.ViewModels;
using System.IO;
using System.Reflection;

namespace MaterialChartPlugin
{
    [Export(typeof(IPlugin))]
    [ExportMetadata("Guid", "56B66906-608A-4BCC-9FE2-6B3B0093F377")]
    [ExportMetadata("Title", "MaterialChart")]
    [ExportMetadata("Description", "資材の推移をグラフで表示します。")]
    [ExportMetadata("Version", PluginVersion.Value)]
    [ExportMetadata("Author", "@terry_u16")]
    [Export(typeof(ITool))]
    [Export(typeof(IRequestNotify))]
    [Export(typeof(ILocalizedPluginInfo))]
    public class MaterialChartPlugin : IPlugin, ITool, IRequestNotify, ILocalizedPluginInfo
    {
        private ToolViewModel viewModel;

        [Import]
        public ISenkaProvider SenkaProvider { get; set; }

        public event EventHandler<NotifyEventArgs> NotifyRequested;

        public string Name => "Material";

        string ILocalizedPluginInfo.Title => "MaterialChart";

        string ILocalizedPluginInfo.Description => ResourceService.Current["MaterialChart_Description"];

        public void InvokeNotifyRequested(NotifyEventArgs e) => this.NotifyRequested?.Invoke(this, e);

        // タブ表示する度に new されてしまうが、毎回 new しないとグラフが正常に表示されない模様？
        public object View => new ToolView() { DataContext = viewModel };

        static MaterialChartPlugin()
        {
            try
            {
                var currentDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

                // このクラスの何らかのメンバーにアクセスされたら読み込み
                // 読み込みに失敗したら例外が投げられてプラグインだけが死ぬ（はず）
                var toolkitPath = Path.Combine(currentDir, "System.Windows.Controls.DataVisualization.Toolkit.dll");
                if (File.Exists(toolkitPath))
                    Assembly.LoadFrom(toolkitPath);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                throw;
            }
        }

        public MaterialChartPlugin()
        {
            try
            {
                Models.Settings.SettingsProviders.MigrateLegacyData();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"MaterialChartPlugin data migration failed: {ex}");
                System.Windows.MessageBox.Show(
                    string.Format(ResourceService.Current["MaterialChart_MigrationFailed"], ex.Message),
                    "MaterialChart", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                throw;
            }
        }

        public void Initialize()
        {
            viewModel = new ToolViewModel(this, SenkaProvider);
            viewModel.InitializeAsync().ContinueWith(t =>
            {
                if (t.IsFaulted)
                    System.Diagnostics.Debug.WriteLine($"MaterialChartPlugin Initialize failed: {t.Exception}");
            }, TaskScheduler.Default);
        }

    }
}

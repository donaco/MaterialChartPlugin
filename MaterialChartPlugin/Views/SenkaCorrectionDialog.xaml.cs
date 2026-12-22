using System.Globalization;
using System.Linq;
using System.Windows;
using Grabacr07.KanColleViewer.Controls.Metro;
using Grabacr07.KanColleViewer.Controls.Globalization;
using System.ComponentModel;
using MaterialChartPlugin.ViewModels;

namespace MaterialChartPlugin.Views
{
	public partial class SenkaCorrectionDialog : MetroWindow
	{
		private readonly ToolViewModel viewModel;

		public SenkaCorrectionDialog(ToolViewModel viewModel)
		{
			InitializeComponent();
			this.viewModel = viewModel;
			Loaded += (_, _) => SenkaInput.Focus();
			PropertyChangedEventManager.AddHandler(ResourceService.Current, this.OnCultureChanged, "Item[]");
		}

		private void OnCultureChanged(object sender, PropertyChangedEventArgs e)
		{
			if (!string.IsNullOrEmpty(ErrorText.Text)) ErrorText.Text = ResourceService.Current["MaterialChart_SenkaInvalid"];
		}

		private void Apply_Click(object sender, RoutedEventArgs e)
		{
			var text = SenkaInput.Text;
			if (text.Length == 0 || text.Length > 4 || text.Any(c => c < '0' || c > '9')
				|| !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
			{
				ErrorText.Text = ResourceService.Current["MaterialChart_SenkaInvalid"];
				SenkaInput.Focus();
				return;
			}

			if (viewModel.SetCurrentSenka(value)) DialogResult = true;
		}
	}
}

using System.Globalization;
using System.Linq;
using System.Windows;
using Grabacr07.KanColleViewer.Controls.Metro;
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
		}

		private void Apply_Click(object sender, RoutedEventArgs e)
		{
			var text = SenkaInput.Text;
			if (text.Length == 0 || text.Length > 4 || text.Any(c => c < '0' || c > '9')
				|| !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
			{
				ErrorText.Text = "0～9999 の整数を入力してください。";
				SenkaInput.Focus();
				return;
			}

			if (viewModel.SetCurrentSenka(value)) DialogResult = true;
		}
	}
}

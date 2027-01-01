using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using Grabacr07.KanColleViewer.Controls.Metro;
using MaterialChartPlugin.Globalization;
using System.ComponentModel;
using MaterialChartPlugin.ViewModels;

namespace MaterialChartPlugin.Views
{
	public partial class SenkaCorrectionDialog : MetroWindow
	{
		private readonly ToolViewModel viewModel;
		private string errorKey;

		public SenkaCorrectionDialog(ToolViewModel viewModel)
		{
			InitializeComponent();
			this.viewModel = viewModel;
			Loaded += (_, _) => SenkaInput.Focus();
			PropertyChangedEventManager.AddHandler(ResourceService.Current, this.OnCultureChanged, "Item[]");
		}

		private void OnCultureChanged(object sender, PropertyChangedEventArgs e)
		{
			if (errorKey != null) ErrorText.Text = ResourceService.Current[errorKey];
		}

		private void ShowInputError(string key, System.Windows.Controls.TextBox input)
		{
			errorKey = key;
			ErrorText.Text = ResourceService.Current[key];
			input.Focus();
		}

		private static bool TryReadOptional(string text, out int? value)
		{
			value = null;
			if (text.Length == 0) return true;
			if (text.Any(c => c < '0' || c > '9')
				|| !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)) return false;
			value = parsed;
			return true;
		}

		private void Apply_Click(object sender, RoutedEventArgs e)
		{
			var text = SenkaInput.Text;
			if (!Regex.IsMatch(text, @"\A[0-9]{1,4}(?:\.[0-9]{1,2})?\z")
				|| !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
			{
				ShowInputError("MaterialChart_SenkaInvalid", SenkaInput);
				return;
			}
			if ((value > 9999 || value != decimal.Truncate(value)) && !viewModel.SupportsFractionalSenkaCorrections)
			{
				ShowInputError("MaterialChart_SenkaNotReady", SenkaInput);
				return;
			}

			if (!TryReadOptional(SpecialInput.Text, out var special))
			{
				ShowInputError("MaterialChart_SenkaAdditionalInvalid", SpecialInput);
				return;
			}
			if (!TryReadOptional(CarryInput.Text, out var carry))
			{
				ShowInputError("MaterialChart_SenkaAdditionalInvalid", CarryInput);
				return;
			}
			if ((special.HasValue || carry.HasValue) && !viewModel.SupportsFractionalSenkaCorrections)
			{
				ShowInputError("MaterialChart_SenkaNotReady", SpecialInput);
				return;
			}

			if (viewModel.SetCurrentSenka(value, special, carry)) DialogResult = true;
		}
	}
}

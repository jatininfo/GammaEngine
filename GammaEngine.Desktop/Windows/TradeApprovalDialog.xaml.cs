using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using GammaEngine.Core.Models;
using GammaEngine.Execution.Interfaces;

namespace GammaEngine.Desktop.Windows
{
    public partial class TradeApprovalDialog : Window
    {
        private readonly TradeSignal _signal;
        private TaskCompletionSource<ApprovalResult>? _tcs;

        public TradeApprovalDialog(TradeSignal signal)
        {
            InitializeComponent();
            _signal = signal;
            PopulateFields();
        }

        private void PopulateFields()
        {
            StrategyText.Text = _signal.StrategyName;
            InstrumentText.Text = _signal.Strike.InstrumentToken;
            OptionTypeText.Text = _signal.Strike.OptionType;
            StrikeText.Text = _signal.Strike.StrikePrice.ToString("0.00");
            LtpText.Text = _signal.Strike.Ltp.ToString("0.00");
            LimitPriceText.Text = _signal.SuggestedLimitPrice.ToString("0.00");
            StrengthText.Text = _signal.Strength.ToString();
            RationaleText.Text = _signal.Rationale ?? "No details available.";
        }

        public Task<ApprovalResult> ShowDialogAsync()
        {
            _tcs = new TaskCompletionSource<ApprovalResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            this.ShowDialog();
            return _tcs.Task;
        }

        private void ApproveButton_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(QuantityInput.Text, out int qty) || qty <= 0)
            {
                MessageBox.Show("Please enter a valid quantity (> 0).", "Invalid Input", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            _tcs?.TrySetResult(new ApprovalResult(true, qty));
            this.Close();
        }

        private void RejectButton_Click(object sender, RoutedEventArgs e)
        {
            _tcs?.TrySetResult(new ApprovalResult(false, 0));
            this.Close();
        }

        private void QuantityInput_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !Regex.IsMatch(e.Text, @"^\d+$");
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            _tcs?.TrySetCanceled();
        }
    }
}

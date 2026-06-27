using System;
using System.Windows;

namespace GammaEngine.Desktop.Windows
{
    public partial class OrderWindow : Window
    {
        public OrderWindow()
        {
            InitializeComponent();
        }

        public string Instrument => InstrumentText.Text;
        public int Quantity => int.TryParse(QuantityText.Text, out var q) ? q : 0;
        public decimal LimitPrice => decimal.TryParse(LimitPriceText.Text, out var p) ? p : 0m;

        public void SetDefaults(string instrument, int quantity, decimal limitPrice)
        {
            InstrumentText.Text = instrument;
            QuantityText.Text = quantity.ToString();
            LimitPriceText.Text = limitPrice.ToString("0.00");
        }

        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = true;
            this.Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}

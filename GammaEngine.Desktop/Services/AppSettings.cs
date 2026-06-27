namespace GammaEngine.Desktop.Services;

public class AppSettings
{
    public string SelectedProviderId { get; set; } = string.Empty;
    public int DefaultQuantity { get; set; } = 1;
    public decimal DefaultLimitPrice { get; set; }
    public decimal MaxOrderValue { get; set; } = 25000m; // ₹25,000
    public int MaxOrdersPerDay { get; set; } = 50;
}

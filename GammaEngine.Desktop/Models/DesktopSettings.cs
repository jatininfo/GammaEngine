namespace GammaEngine.Desktop.Models;

public sealed class DesktopSettings
{
    public string SelectedProviderId { get; set; } = "Dhan";
    public int DefaultOrderQuantity { get; set; } = 1;
    public decimal DefaultLimitOffset { get; set; } = 0.00m;
}

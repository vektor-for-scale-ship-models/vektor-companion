using Avalonia.Media;

namespace Vektor.Desktop.ViewModels;

public sealed class AzipodDemoUnitViewModel(string name, double azimuth, double thrust) : ViewModelBase
{
    private double _azimuth = azimuth;
    private double _thrust = thrust;

    public string Name { get; } = name;
    public double Azimuth
    {
        get => _azimuth;
        set
        {
            if (SetField(ref _azimuth, value)) OnPropertyChanged(nameof(Direction));
        }
    }
    public double Thrust
    {
        get => _thrust;
        set
        {
            if (!SetField(ref _thrust, value)) return;
            OnPropertyChanged(nameof(ArrowLength));
            OnPropertyChanged(nameof(ArrowTop));
            OnPropertyChanged(nameof(ArrowVisible));
        }
    }
    public RotateTransform Direction => new(Azimuth);
    public double ArrowLength => 10 + Thrust * .45;
    public double ArrowTop => 73 - ArrowLength;
    public bool ArrowVisible => Thrust > 0;
}

namespace Vektor.Desktop.ViewModels.Graph;

public sealed class ComponentNodeContentViewModel : ViewModelBase
{
    private string _limit = "25";
    private string _xCenter = "1500";
    private string _yCenter = "1500";

    public ComponentNodeContentViewModel(string title)
    {
        Title = title;
    }

    public string Title { get; }

    public string Limit
    {
        get => _limit;
        set => SetField(ref _limit, value);
    }

    public string XCenter
    {
        get => _xCenter;
        set => SetField(ref _xCenter, value);
    }

    public string YCenter
    {
        get => _yCenter;
        set => SetField(ref _yCenter, value);
    }
}

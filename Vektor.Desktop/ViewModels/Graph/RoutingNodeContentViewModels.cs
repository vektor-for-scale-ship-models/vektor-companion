namespace Vektor.Desktop.ViewModels.Graph;

public sealed class EndpointGroupNodeContentViewModel
{
    public EndpointGroupNodeContentViewModel(string title, IReadOnlyList<string> endpoints)
    {
        Title = title;
        Endpoints = endpoints;
    }

    public string Title { get; }
    public IReadOnlyList<string> Endpoints { get; }
}



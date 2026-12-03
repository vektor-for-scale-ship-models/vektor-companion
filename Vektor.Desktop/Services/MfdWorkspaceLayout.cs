namespace Vektor.Desktop.Services;

public enum MfdWorkspaceSize { Narrow, Compact, Wide }

public static class MfdWorkspaceLayout
{
    public static MfdWorkspaceSize Resolve(double width, double height)
    {
        if (width < 700 || height < 500) return MfdWorkspaceSize.Narrow;
        if (width < 1000 || height < 700) return MfdWorkspaceSize.Compact;
        return MfdWorkspaceSize.Wide;
    }
}

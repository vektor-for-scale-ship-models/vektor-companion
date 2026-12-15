using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Vektor.Desktop.Views;

public sealed class OmniCommandBar : Control
{
    internal double? Value {get;set;}
    public override void Render(DrawingContext c)
    {
        base.Render(c);
        var w=Bounds.Width;var h=Bounds.Height;if(w<=0||h<=0)return;
        var bg=this.TryFindResource("VektorPanelAltBrush",ActualThemeVariant,out var a)&&a is IBrush ab?ab:Brushes.DimGray;
        var accent=this.TryFindResource("VektorGraphAccentBrush",ActualThemeVariant,out var b)&&b is IBrush bb?bb:Brushes.Goldenrod;
        c.DrawRectangle(bg,null,new Rect(0,h/4,w,h/2),2,2);
        if(Value is double u){var d=Math.Clamp(u,-1,1)*w/2;c.DrawRectangle(accent,null,new Rect(w/2+Math.Min(0,d),h/4,Math.Abs(d),h/2));}
        c.DrawLine(new Pen(Brushes.Gray,1),new Point(w/2,1),new Point(w/2,h-1));
    }
}

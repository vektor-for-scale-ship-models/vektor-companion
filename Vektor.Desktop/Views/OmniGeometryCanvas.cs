using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

/// <summary>Fixed-axis symbols are derived exclusively from the physical draft.</summary>
public sealed class OmniGeometryCanvas : Control
{
    internal IReadOnlyDictionary<string,double> Draft {get;set;}=OmniGeometry.Barge();
    internal double HullLength {get;set;}=1.6;
    internal double HullBeam {get;set;}=1;
    internal bool Boat {get;set;}
    internal bool Editing {get;set;}
    internal int Selected {get;set;}=-1;
    internal bool ShowAxes {get;set;}=true;
    internal bool ShowArms {get;set;}=true;
    internal double?[] Commands {get;set;}=new double?[4];
    internal event Action<int>? SelectedDrive;
    internal event Action<int,double,double>? Moved;
    private int _drag=-1;
    private Point _dragOrigin;
    private Vector _grabOffset;
    private double _dragScale;
    private bool CompactPreview => !Editing && Bounds.Height<150;
    private (Point Origin,double Scale) Transform()
    {
        if(_drag>=0) return (_dragOrigin,_dragScale);
        var x=Math.Max(HullLength/2,Enumerable.Range(0,4).Max(i=>Math.Abs(Draft[OmniGeometry.Key(i,"X")])));
        var y=Math.Max(HullBeam/2,Enumerable.Range(0,4).Max(i=>Math.Abs(Draft[OmniGeometry.Key(i,"Y")])));
        // Grow the margins gradually as the overview is resized, avoiding a
        // sudden hull-size jump at the compact/full rendering threshold.
        var pad=Bounds.Width<150?8:Editing?42:25;
        return (new Point(Bounds.Width/2,Bounds.Height/2),Math.Max(.001,Math.Min(Math.Max(1,Bounds.Width/2-pad)/Math.Max(.05,y),Math.Max(1,Bounds.Height/2-pad)/Math.Max(.05,x))));
    }
    private Point Position(int i,Point o,double s)=>OmniGeometry.ToCanvas(Draft[OmniGeometry.Key(i,"X")],Draft[OmniGeometry.Key(i,"Y")],o,s);
    private IBrush Brush(string key,IBrush fallback)=>this.TryFindResource(key,ActualThemeVariant,out var v)&&v is IBrush b?b:fallback;
    public override void Render(DrawingContext c)
    {
        base.Render(c);
        if(Bounds.Width<20||Bounds.Height<20) return;
        c.DrawRectangle(Brushes.Transparent,null,new Rect(Bounds.Size));
        var(o,s)=Transform(); var miniature=Bounds.Width<150;
        var text=Brush("VektorTextBrush",Brushes.White); var muted=Brush("VektorMutedTextBrush",Brushes.Gray);
        var accent=Brush("VektorGraphAccentBrush",Brushes.Goldenrod); var border=Brush("VektorGraphBorderBrush",Brushes.DimGray);
        var compact=CompactPreview;
        var symbolScale=Math.Clamp(Math.Min(Bounds.Height,Bounds.Width)/300,.65,1.8);
        var hullFill=Brush("VektorPanelAltBrush",Brushes.Transparent);
        var w=HullBeam*s; var h=HullLength*s;
        var hull=new Rect(o.X-w/2,o.Y-h/2,w,h);
        if(Boat)
        {
            var path=new StreamGeometry(); using(var g=path.Open()) {g.BeginFigure(new Point(o.X,hull.Y),true);g.LineTo(new Point(hull.Right,hull.Y+h*.28));g.LineTo(new Point(hull.Right,hull.Bottom));g.LineTo(new Point(hull.X,hull.Bottom));g.LineTo(new Point(hull.X,hull.Y+h*.28));g.EndFigure(true);} c.DrawGeometry(hullFill,new Pen(compact?accent:border,1.5),path);
        }
        else c.DrawRectangle(hullFill,new Pen(compact?accent:border,1.5),hull,Math.Min(12,w*.1),Math.Min(12,w*.1));
        if(Editing)
        {
            // Physical grid in centimetres. Keep 1 cm snapping at every zoom;
            // skip only minor *drawn* lines if the scale is too small to resolve them.
            var stepCm=1d;
            while(s*stepCm/100<7)stepCm*=10;
            var step=s*stepCm/100;
            if(double.IsFinite(step)&&step>0)
            {
                var minor=new Pen(border,.5);var major=new Pen(muted,.8);
                for(var j=(int)Math.Ceiling(-o.X/step);j*step+o.X<Bounds.Width;j++)
                {var pos=o.X+j*step;c.DrawLine(j%10==0?major:minor,new Point(pos,0),new Point(pos,Bounds.Height));}
                for(var j=(int)Math.Ceiling(-o.Y/step);j*step+o.Y<Bounds.Height;j++)
                {var pos=o.Y+j*step;c.DrawLine(j%10==0?major:minor,new Point(0,pos),new Point(Bounds.Width,pos));}
            }
            Label(c,$"Grid {stepCm:0} cm · snap 1 cm",new Point(8,6),muted,false,11);
        }
        if(ShowAxes)
        {
            c.DrawLine(new Pen(muted,.7),new Point(o.X,hull.Y),new Point(o.X,hull.Bottom));
            c.DrawLine(new Pen(muted,.7),new Point(hull.X,o.Y),new Point(hull.Right,o.Y));
        }
        c.DrawEllipse(text,null,o,2,2);
        if(!miniature){ Label(c,"FORWARD +X",new Point(o.X,hull.Y-(compact?17:21)),accent,true,compact?11:13);if(!compact){Label(c,"+Y starboard",new Point(hull.Right+4,o.Y+4),muted,false);Label(c,"0, 0",o+new Vector(5,5),muted,false);} }
        var labels=new List<Rect>();
        for(int i=0;i<4;i++)
        {
            var p=Position(i,o,s);var b=i==Selected||Editing||Commands[i] is not null?accent:text;var pen=new Pen(b,i==Selected?2.6:2, dashStyle:!Editing&&Commands[i] is null?DashStyle.Dash:null);
            var size=miniature?5:12*symbolScale; var span=miniature?10:20*symbolScale;
            if(ShowArms&&!miniature)c.DrawLine(new Pen(muted,.8),p,i<2?new Point(o.X,p.Y):new Point(p.X,o.Y));
            if(i==Selected&&!miniature)c.DrawEllipse(null,new Pen(accent,1.5),p,23,23);
            c.DrawRectangle(null,pen,new Rect(p.X-(i<2?size*.55:size),p.Y-(i<2?size:size*.55),i<2?size:2*size,i<2?2*size:size),3,3);
            var axis=i<2?new Vector(0,-1):new Vector(1,0);
            if(Editing||Commands[i] is null)
            {
                // fixed axis, double-ended (not an actual thrust command)
                c.DrawLine(pen,p-axis*span,p+axis*span); Arrow(c,p+axis*span,axis,pen,miniature?3:5);Arrow(c,p-axis*span,-axis,pen,miniature?3:5);
            }
            else if(Commands[i] is double u && Math.Abs(u)>.01)
            {
                var dir=axis*Math.Sign(u);var tip=p+dir*(compact?9+Math.Abs(u)*19:18+Math.Abs(u)*35);var live=new Pen(Brushes.MediumSeaGreen,2.6);c.DrawLine(live,p,tip);Arrow(c,tip,dir,live,6);
            }
            if(!miniature)
            {
                // In the standard 208px installation preview, put transverse labels
                // beside the symbols so they cannot collide with the forward heading.
                var font=Math.Clamp(11*symbolScale,10,15);
                var formatted=new FormattedText(OmniGeometry.Names[i],System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),font,b);
                var fw=formatted.Width;var fh=font+4;
                var offsets=i<2?new[]{new Vector(-fw/2,-span-fh),new Vector(-fw/2,span+3),new Vector(span+4,-fh/2),new Vector(-span-fw-4,-fh/2)}:new[]{new Vector(span+4,-fh/2),new Vector(-span-fw-4,-fh/2),new Vector(-fw/2,-span-fh),new Vector(-fw/2,span+3)};
                var options=offsets.Select(offset=>new Rect(Math.Clamp(p.X+offset.X,1,Math.Max(1,Bounds.Width-fw-1)),Math.Clamp(p.Y+offset.Y,1,Math.Max(1,Bounds.Height-fh-1)),fw,fh)).ToArray();
                var rect=options.FirstOrDefault(q=>!labels.Any(l=>q.X<l.Right&&q.Right>l.X&&q.Y<l.Bottom&&q.Bottom>l.Y));
                if(rect.Width<=0)rect=options[0];
                labels.Add(rect);c.DrawText(formatted,new Point(rect.X,rect.Y));
            }
        }
        if(!miniature&&!compact)Label(c,$"{HullLength*100:0} × {HullBeam*100:0} cm",new Point(o.X,Bounds.Height-18),muted);
    }
    private static void Label(DrawingContext c,string value,Point p,IBrush brush,bool center=true,double fontSize=13)
    {
        var f=new FormattedText(value,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),fontSize,brush);
        c.DrawText(f,center?new Point(p.X-f.Width/2,p.Y):p);
    }
    private static void Arrow(DrawingContext c,Point p,Vector axis,Pen pen,double size)
    {var n=new Vector(-axis.Y,axis.X); c.DrawLine(pen,p,p-axis*size+n*size*.65);c.DrawLine(pen,p,p-axis*size-n*size*.65);}
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);if(!Editing)return;if(!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && e.Pointer.Type != PointerType.Touch)return;
        var(o,s)=Transform();var p=e.GetPosition(this);
        double DistanceSquared(int index)
        {
            var center=Position(index,o,s);
            var dx=center.X-p.X;
            var dy=center.Y-p.Y;
            return dx*dx+dy*dy;
        }
        var i=Enumerable.Range(0,4).OrderBy(DistanceSquared).First();
        if(DistanceSquared(i)>27*27)return;
        SelectedDrive?.Invoke(i);
        if(!Editing){e.Handled=true;return;}
        _drag=i;_dragOrigin=o;_dragScale=s;var center=Position(i,o,s);_grabOffset=new Vector(p.X-center.X,p.Y-center.Y);e.Pointer.Capture(this);e.Handled=true;
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);if(_drag<0||!Editing)return;var(x,y)=OmniGeometry.FromCanvas(e.GetPosition(this)-_grabOffset,_dragOrigin,_dragScale);Moved?.Invoke(_drag,x,y);e.Handled=true;
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {base.OnPointerReleased(e);if(_drag<0)return;_drag=-1;e.Pointer.Capture(null);InvalidateVisual();e.Handled=true;}
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e){base.OnPointerCaptureLost(e);_drag=-1;InvalidateVisual();}
}

using Avalonia;

namespace Vektor.Desktop.ViewModels;

// Parameter draft and geometry math, independent of transport and view events.
internal static class OmniGeometry
{
    internal static readonly string[] Names = ["OMNI1", "OMNI2", "OMNIB", "OMNIS"];
    internal static readonly string[] MotorPrefixes = ["OMNI1", "OMNI2", "THR_BOW", "THR_STN"];
    internal static readonly string[] OutputEndpoints = ["OMNI1.MOT_OUT", "OMNI2.MOT_OUT", "THRBOW.OUT", "THRSTN.OUT"];
    internal static readonly string[] TelemetryNames = ["OMNI1_PWM", "OMNI2_PWM", "THRBOW_PWM", "THRSTN_PWM"];
    internal static readonly string[] Fields = ["X", "Y", "F", "SIGN", "MID", "MAX", "SLEW", "ENABLE"];
    internal static readonly string[] Enables = MotorPrefixes.Select(n => n + "_ENABLE").ToArray();
    internal static readonly string[] Limits = ["VNAV_AL_MAX_SRG", "VNAV_AL_MAX_SWAY", "VNAV_AL_MAX_YAW"];
    internal static string Key(int i, string field) => (field is "X" or "Y" or "F" or "SIGN" ? Names[i] : MotorPrefixes[i]) + "_" + field;
    internal static readonly string[] DraftNames = Enumerable.Range(0,4).SelectMany(i => Fields.Select(f => Key(i,f)))
        .Concat(new[]{"OMNI_DB","THR_TEL_HZ"}).Concat(Limits).ToArray();
    internal static readonly string[] ParameterNames = DraftNames.Append("OMNI_CONF").Distinct().ToArray();
    internal static Dictionary<string,double> Barge()
    {
        var result = new Dictionary<string,double>();
        double[] x = [0,0,.6,-.6], y = [-.4,.4,0,0];
        for (var i=0;i<4;i++)
        {
            double[] values = [x[i],y[i],15,1,1500,1,2,0];
            for(var j=0;j<Fields.Length;j++) result[Key(i,Fields[j])] = values[j];
        }
        result["OMNI_DB"]=30; result["THR_TEL_HZ"]=5;
        foreach(var n in Limits) result[n]=30;
        return result;
    }
    internal static (double Surge,double Sway,double Yaw) Capacity(IReadOnlyDictionary<string,double> d)
    {
        var a=Math.Min(d["OMNI1_F"],d["OMNI2_F"]); var b=Math.Min(d["OMNIB_F"],d["OMNIS_F"]);
        return (2*a,2*b,Math.Abs(d["OMNI1_Y"]-d["OMNI2_Y"])*a+Math.Abs(d["OMNIB_X"]-d["OMNIS_X"])*b);
    }
    internal static bool ValidParameter(string name,double value)
    {
        if(!double.IsFinite(value)||!ParameterNames.Contains(name))return false;
        if(name=="OMNI_CONF")return value is 0 or 1;
        if(name=="OMNI_DB")return value>=0&&value<=250&&value==Math.Truncate(value);
        var field=name[(name.LastIndexOf('_')+1)..];
        return field switch
        {
            "X" or "Y"=>true,"F"=>value>=0,"SIGN"=>value is -1 or 1,
            "MID"=>value>1000&&value<2000&&value==Math.Truncate(value),"MAX"=>value>0&&value<=1,
            "SLEW"=>value>0&&value<=100,"ENABLE"=>value is 0 or 1,_=>false
        };
    }
    internal static bool Valid(IReadOnlyDictionary<string,double> d)
    {
        if(DraftNames.Any(n=>!d.TryGetValue(n,out var v)||!double.IsFinite(v))) return false;
        for(var i=0;i<4;i++)
        {
            double Get(string f)=>d[Key(i,f)];
            if(Get("F")<=0 || Get("SIGN") is not (-1 or 1) || Get("MID")<=1000 || Get("MID")>=2000 || Get("MID")!=Math.Truncate(Get("MID")) ||
               Get("MAX")<=0 || Get("MAX")>1 || Get("SLEW")<=0 || Get("SLEW")>100 || Get("ENABLE") is not (0 or 1)) return false;
        }
        return d["OMNI_DB"] is >=0 and <=250 && d["OMNI_DB"]==Math.Truncate(d["OMNI_DB"]) &&
               d["THR_TEL_HZ"]>=0 && d["THR_TEL_HZ"]<=50 && d["THR_TEL_HZ"]==Math.Truncate(d["THR_TEL_HZ"]) &&
               Limits.All(n=>d[n]>=0) &&
               (Math.Abs(d["OMNI1_Y"]-d["OMNI2_Y"])>1e-5 || Math.Abs(d["OMNIB_X"]-d["OMNIS_X"])>1e-5);
    }
    internal static double? Command(IReadOnlyDictionary<string,double>? draft,int index,double? pulse)
    {
        if(draft is null || pulse is not double p || p<1000 || p>2000)return null;
        var mid=draft[Key(index,"MID")];
        var travel=Math.Min(mid-1000,2000-mid)*draft[Key(index,"MAX")];
        return travel>0?Math.Clamp((p-mid)*draft[Key(index,"SIGN")]/travel,-1,1):null;
    }
    internal static Point ToCanvas(double x,double y,Point origin,double scale)=>new(origin.X+y*scale,origin.Y-x*scale);
    internal static (double X,double Y) FromCanvas(Point p,Point origin,double scale)=>(Math.Round((origin.Y-p.Y)/scale,2),Math.Round((p.X-origin.X)/scale,2));
}

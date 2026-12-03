using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

/// <summary>GPS, fused position, and STATUSTEXT presentation for the Hardware subpages.</summary>
public sealed partial class HardwareViewModel
{
    public void Receive(ReceivedGpsRaw gps)
    {
        var hasFix = gps.FixType >= 2;
        GpsFix = FixName(gps.FixType);
        GpsSatellites = gps.Satellites == byte.MaxValue ? "Unknown" : gps.Satellites.ToString();
        GpsLatitude = hasFix ? $"{gps.Lat / 1e7:F7}°" : "—";
        GpsLongitude = hasFix ? $"{gps.Lon / 1e7:F7}°" : "—";
        GpsAltitudeMsl = hasFix ? $"{gps.AltMm / 1000.0:F2} m" : "—";
        GpsAltitudeEllipsoid = hasFix && gps.AltEllipsoidMm is { } ellipsoid ? $"{ellipsoid / 1000.0:F2} m" : "—";
        GpsGroundSpeed = gps.VelocityCms == ushort.MaxValue ? "—" : $"{gps.VelocityCms / 100.0:F2} m/s";
        GpsCourseOverGround = gps.CogCdeg == ushort.MaxValue ? "—" : $"{gps.CogCdeg / 100.0:F1}°";
        GpsHdop = gps.Eph == ushort.MaxValue ? "—" : (gps.Eph / 100.0).ToString("F2");
        GpsVdop = gps.Epv == ushort.MaxValue ? "—" : (gps.Epv / 100.0).ToString("F2");
        GpsHorizontalAccuracy = gps.HorizontalAccuracyMm is { } hAcc ? $"{hAcc / 1000.0:F2} m" : "—";
        GpsVerticalAccuracy = gps.VerticalAccuracyMm is { } vAcc ? $"{vAcc / 1000.0:F2} m" : "—";
        GpsSpeedAccuracy = gps.VelocityAccuracyMmPerSec is { } sAcc ? $"{sAcc / 1000.0:F2} m/s" : "—";
        GpsHeadingAccuracy = gps.HeadingAccuracyDegE5 is { } hdgAcc ? $"{hdgAcc / 100000.0:F2}°" : "—";
        GpsYaw = FormatGpsYaw(gps.YawCdeg);
        GpsTimestamp = FormatGpsTimestamp(gps.TimeUsec);

        GpsStatus = $"{GpsFix} · {(gps.Satellites == byte.MaxValue ? "satellites unknown" : $"{gps.Satellites} satellites")}";
        GpsPosition = hasFix ? $"{gps.Lat / 1e7:F7}, {gps.Lon / 1e7:F7} · {gps.AltMm / 1000.0:F1} m MSL" : "No position fix";
        GpsMotion = gps.VelocityCms == ushort.MaxValue ? "Speed unknown" : $"{gps.VelocityCms / 100.0:F2} m/s · COG {GpsCourseOverGround}";
        GpsAccuracy = $"HDOP {GpsHdop} · VDOP {GpsVdop}";
    }

    public void Receive(ReceivedGlobalPosition position)
    {
        NavLatitude = $"{position.Lat / 1e7:F7}°";
        NavLongitude = $"{position.Lon / 1e7:F7}°";
        NavAltitudeMsl = $"{position.AltMm / 1000.0:F2} m";
        NavRelativeAltitude = $"{position.RelativeAltMm / 1000.0:F2} m";
        NavVelocityNorth = $"{position.VxCms / 100.0:F2} m/s";
        NavVelocityEast = $"{position.VyCms / 100.0:F2} m/s";
        NavVelocityDown = $"{position.VzCms / 100.0:F2} m/s";
        var speed = Math.Sqrt(position.VxCms * (double)position.VxCms + position.VyCms * (double)position.VyCms) / 100.0;
        NavGroundSpeed = $"{speed:F2} m/s";
        NavHeading = position.HeadingCdeg == ushort.MaxValue ? "—" : $"{position.HeadingCdeg / 100.0:F1}°";
        NavEstimateStatus = $"EKF/fused vessel position · {NavGroundSpeed} · heading {NavHeading}";
    }

    public void Receive(ReceivedStatusText status)
    {
        if (string.IsNullOrWhiteSpace(status.Text)) return;
        StatusMessages.Insert(0, new HardwareStatusRow(DateTime.Now.ToString("HH:mm:ss"), SeverityName(status.Severity), status.Text));
        while (StatusMessages.Count > 100) StatusMessages.RemoveAt(StatusMessages.Count - 1);
        StatusTextSummary = $"{StatusMessages.Count} STATUSTEXT message{(StatusMessages.Count == 1 ? "" : "s")} received since connection.";
    }

}

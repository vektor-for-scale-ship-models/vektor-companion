namespace Vektor.Desktop.Services;

public enum ArduPilotDeviceCategory
{
    Imu,
    Compass
}

public readonly record struct DecodedArduPilotDeviceId(
    uint RawId,
    byte BusType,
    string BusTypeName,
    byte Bus,
    byte Address,
    byte DeviceType,
    string Model)
{
    public string BusDisplay => $"{BusTypeName} {Bus}";
    public string AddressDisplay => BusType switch
    {
        1 => $"0x{Address:X2}",
        2 or 7 => $"dev 0x{Address:X2}",
        3 => $"node {Address} (0x{Address:X2})",
        6 => $"port {Address}",
        _ => $"0x{Address:X2}"
    };

    public string DeviceTypeDisplay => BusType == 3
        ? DeviceType == 0 ? "sensor —" : $"sensor {DeviceType - 1}"
        : $"0x{DeviceType:X2}";
}

// ArduPilot encodes device identity into a 24-bit value that is intentionally
// small enough to survive the MAVLink PARAM_VALUE float transport exactly.
// Layout: bus type[2:0], bus[7:3], address[15:8], device type[23:16].
public static class ArduPilotDeviceId
{
    public static bool TryDecode(double parameterValue, ArduPilotDeviceCategory category, out DecodedArduPilotDeviceId decoded)
    {
        var rounded = Math.Round(parameterValue);
        if (rounded <= 0 || rounded > 0x00FF_FFFF || Math.Abs(parameterValue - rounded) > 0.01)
        {
            decoded = default;
            return false;
        }

        var raw = (uint)rounded;
        var busType = (byte)(raw & 0x07);
        var bus = (byte)((raw >> 3) & 0x1F);
        var address = (byte)((raw >> 8) & 0xFF);
        var deviceType = (byte)((raw >> 16) & 0xFF);
        var model = busType == 3
            ? category == ArduPilotDeviceCategory.Compass ? "DroneCAN magnetometer" : "DroneCAN IMU"
            : category == ArduPilotDeviceCategory.Compass ? CompassName(deviceType) : ImuName(deviceType);
        decoded = new DecodedArduPilotDeviceId(raw, busType, BusName(busType), bus, address, deviceType, model);
        return true;
    }

    private static string BusName(byte value) => value switch
    {
        0 => "Unknown",
        1 => "I2C",
        2 => "SPI",
        3 => "DroneCAN",
        4 => "SITL",
        5 => "MSP",
        6 => "Serial",
        7 => "WSPI",
        _ => $"Bus {value}"
    };

    private static string ImuName(byte value) => value switch
    {
        0x09 => "BMI160",
        0x10 => "L3G4200D",
        0x11 => "LSM303D",
        0x12 => "BMA180",
        0x13 => "MPU6000",
        0x16 => "MPU9250",
        0x17 => "IIS328DQ",
        0x18 => "LSM9DS1",
        0x21 => "MPU6000",
        0x22 => "L3GD20",
        0x24 => "MPU9250",
        0x25 => "I3G4250D",
        0x26 => "LSM9DS1",
        0x27 => "ICM20789",
        0x28 => "ICM20689",
        0x29 => "BMI055",
        0x2A => "SITL",
        0x2B => "BMI088",
        0x2C => "ICM20948",
        0x2D => "ICM20648",
        0x2E => "ICM20649",
        0x2F => "ICM20602",
        0x30 => "ICM20601",
        0x31 => "ADIS1647x",
        0x32 => "Serial IMU",
        0x33 => "ICM40609",
        0x34 => "ICM42688",
        0x35 => "ICM42605",
        0x36 => "ICM40605",
        0x37 => "IIM42652",
        0x38 => "BMI270",
        0x39 => "BMI085",
        0x3A => "ICM42670",
        0x3B => "ICM45686",
        0x3C => "SCHA63T",
        0x3D => "IIM42653",
        0x3E => "LSM6DSV16X",
        0x3F => "ASM330",
        0x40 => "ADIS16607",
        0x41 => "SCH16T (FPGA)",
        0x42 => "LSM6DSV32X",
        0x43 => "LSM6DSK320X",
        0x44 => "ICM56686",
        _ => $"IMU type 0x{value:X2}"
    };

    private static string CompassName(byte value) => value switch
    {
        0x01 => "HMC5883 (legacy)",
        0x02 => "LSM303D",
        0x04 => "AK8963",
        0x05 => "BMM150",
        0x06 => "LSM9DS1",
        0x07 => "HMC5883",
        0x08 => "LIS3MDL",
        0x09 => "AK0991x",
        0x0A => "IST8310",
        0x0B => "ICM20948",
        0x0C => "MMC3416",
        0x0D => "QMC5883L",
        0x0E => "MAG3110",
        0x0F => "SITL",
        0x10 => "IST8308",
        0x11 => "RM3100",
        0x12 => "RM3100",
        0x13 => "MMC5983",
        0x14 => "AK09918",
        0x15 => "AK09915",
        0x16 => "QMC5883P",
        0x17 => "BMM350",
        0x18 => "IIS2MDC",
        0x19 => "LIS2MDL (legacy)",
        0x1A => "AF9838",
        _ => $"Mag type 0x{value:X2}"
    };
}

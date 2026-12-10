namespace Vektor.Desktop.Services;

// Independent of the advanced lane document and its revision/activation.
public sealed record TimedActionSettings(int Pwm, int Idle, int Value, int DurationMs, int Start)
{
    public static readonly string[] ParameterNames = ["SEQ_PWM", "SEQ_IDLE", "SEQ_VALUE", "SEQ_MS", "SEQ_START"];
    public void Validate()
    {
        if (Pwm is < 0 or > 32 || Start is < 0 or > 2 || Start != 0 && Pwm == 0 ||
            Idle is < 1000 or > 2000 || Value is < 1000 or > 2000 || DurationMs is < 100 or > 60000)
            throw new InvalidDataException("Invalid timed action: select a PWM output, 1000–2000 µs values and 100–60000 ms duration.");
    }
    public int[] Values => [Pwm, Idle, Value, DurationMs, Start];
}

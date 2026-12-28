namespace ReplayDock.Core;

/// <summary>A light downward expander, not spectral/AI speech separation.
/// The gain floor preserves faint onsets; hysteresis/hold avoid chattering.</summary>
public sealed class MicrophoneNoiseGate
{
    private double hold = .24;
    public double Gain { get; private set; } = 1;
    public double Update(double inputPeak, double seconds)
    {
        if (!double.IsFinite(inputPeak) || !double.IsFinite(seconds) || seconds <= 0) return Gain;
        seconds = Math.Min(seconds, .25);
        inputPeak = Math.Max(0, inputPeak);
        // Open at -44 dBFS, close below -50 dBFS after 240ms.
        if (inputPeak >= .00631) hold = .24;
        else if (inputPeak < .00316) hold = Math.Max(0, hold - seconds);
        double target = hold > 0 ? 1 : .125; // About 18 dB attenuation when quiet.
        if (target > Gain) Gain = target; // Restore on the next audio packet.
        else Gain += (target - Gain) * (1 - Math.Exp(-seconds / .12));
        return Gain;
    }
}

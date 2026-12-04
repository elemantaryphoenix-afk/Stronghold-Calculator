namespace StrongholdTracker.Web;

/// <summary>Same ring colors as the desktop app (Okabe-Ito based, brightened for dark backgrounds).</summary>
public static class RingColors
{
    private static readonly string[] Colors =
        ["#E69F00", "#56B4E9", "#F0E442", "#CC79A7", "#2EC4A0", "#F07F3C", "#8FA8FF", "#C8C8C8"];

    public static string Hex(int ringNumber) => Colors[(ringNumber - 1) % Colors.Length];
}

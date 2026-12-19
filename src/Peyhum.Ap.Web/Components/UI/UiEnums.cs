namespace Peyhum.Ap.Web.Components.UI;

public enum ButtonVariant
{
    Primary,
    Secondary,
    Ghost,
    Danger,
    Link,
}

public enum ButtonSize
{
    Small,
    Medium,
    Large,
}

public enum ButtonType
{
    Button,
    Submit,
    Reset,
}

/// <summary>What a badge, alert or stat says. Colour always comes with words, never alone.</summary>
public enum Tone
{
    Neutral,
    Accent,
    Good,
    Caution,
    Bad,
}

/// <summary>Shared class strings, for native inputs and anything that isn't its own component.</summary>
public static class Ui
{
    public const string Input =
        "block h-9 w-full rounded-md border border-line-strong bg-surface px-3 text-sm text-ink shadow-xs " +
        "placeholder:text-ink-4 focus:border-accent focus:outline-2 focus:outline-accent/20 disabled:bg-sunken";

    public const string Select = Input + " pr-8";

    public static string ToneText(Tone tone) => tone switch
    {
        Tone.Accent => "text-accent",
        Tone.Good => "text-good",
        Tone.Caution => "text-caution",
        Tone.Bad => "text-bad",
        _ => "text-ink-3",
    };

    public static string ToneIcon(Tone tone) => tone switch
    {
        Tone.Good => "circle-check",
        Tone.Caution => "triangle-alert",
        Tone.Bad => "circle-alert",
        _ => "info",
    };
}

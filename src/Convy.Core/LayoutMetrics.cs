namespace Convy.Core;

/// <summary>Pixelmaße aus dem Entwurfsbild. Alle Werte in DIP.</summary>
public static class LayoutMetrics
{
    public const double CategoryTile = 76;
    public const double CategoryRadius = 16;
    public const double CategoryGap = 14;

    public const double FormatWidth = 66;
    public const double FormatHeight = 50;
    public const double FormatRadius = 12;
    public const double FormatGap = 8;

    public const double ProfileWidth = 210;
    public const double ProfileHeight = 38;
    public const double ProfileRadius = 11;
    public const double ProfileGap = 6;

    public const double PointerSize = 10;
    public const double PointerGap = 6;
    public const double ConnectorLength = 12;
    public const double ConnectorThickness = 2;

    public const double EstimateHeight = 22;
    public const double EstimateMinWidth = 240;
    public const double EstimateGap = 8;
    public const double OverlayPadding = 28;
    public const double BridgeThickness = 28;

    public const int DefaultHoldMilliseconds = 500;
    public const int MinHoldMilliseconds = 350;
    public const int MaxHoldMilliseconds = 800;
    public const int HoverGraceMilliseconds = 240;
    public const int DragThresholdFallback = 6;
}

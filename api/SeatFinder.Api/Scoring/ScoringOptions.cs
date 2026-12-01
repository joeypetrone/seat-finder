using System.ComponentModel.DataAnnotations;

namespace SeatFinder.Api.Scoring;

/// <summary>
/// Tuning for <see cref="SeatScoringService"/>, read from the "Scoring" section of appsettings.json.
/// The falloffs set how quickly the score fades with distance from the preferred zone.
/// </summary>
/// <remarks>
/// Checked when the app starts (see Program.cs), so a typo in the config stops the API instead of
/// quietly ranking seats wrong. A falloff of 0 would also divide by zero.
/// </remarks>
public class ScoringOptions
{
    public const string SectionName = "Scoring";

    /// <summary>How many rows outside the zone, straight back or forward, before a seat scores 0.</summary>
    [Range(1, 26)]
    public int RowFalloff { get; set; } = 4;

    /// <summary>
    /// How many seats outside the zone, straight left or right, before a seat scores 0. Larger than
    /// the row falloff by default because seats are narrower than rows are deep.
    /// </summary>
    [Range(1, 30)]
    public int SeatFalloff { get; set; } = 6;
}

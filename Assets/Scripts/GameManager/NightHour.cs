using UnityEngine;

// The in-game hours of one night (12 AM -> 6 AM).
// Used by NightManager so the Inspector shows "12 AM", "1 AM"... instead of plain numbers.
// The number is the hour index from the start of the night (12 AM = 0, 6 AM = 6).
public enum NightHour
{
    [InspectorName("12 AM")] TwelveAM = 0,
    [InspectorName("1 AM")] OneAM = 1,
    [InspectorName("2 AM")] TwoAM = 2,
    [InspectorName("3 AM")] ThreeAM = 3,
    [InspectorName("4 AM")] FourAM = 4,
    [InspectorName("5 AM")] FiveAM = 5,
}

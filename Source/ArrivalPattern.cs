namespace TenseiColonists;

// Order matters: it is the index into TenseiSettings.Weights.
public enum ArrivalPattern
{
	Wanderer,
	Chased,
	Prisoner,
	Refugee,
	WildMan,
	DropPod
}

internal static class ArrivalPatternExt
{
	public const int Count = 6;

	// Babies cannot walk in, be captured or run from raiders; a drop pod can carry them.
	public static bool AllowsBabies(this ArrivalPattern p) => p == ArrivalPattern.DropPod;

	public static string LabelKey(this ArrivalPattern p) => "TC_Pattern_" + p;
}

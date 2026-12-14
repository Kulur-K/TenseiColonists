using System.Collections.Generic;
using Verse;

namespace TenseiColonists;

public class TenseiSettings : ModSettings
{
	public const float DefaultMtbDays = 15f;
	public const float DefaultGraceDays = 3f;
	public static readonly int[] DefaultWeights = { 4, 2, 2, 2, 1, 2 };

	// Average days between arrivals, and how long after the start of a game nobody arrives.
	public float MtbDays = DefaultMtbDays;
	public float GraceDays = DefaultGraceDays;

	// Relative weight (0-10) of each ArrivalPattern.
	public int[] Weights = (int[])DefaultWeights.Clone();

	// true: the saved birth date decides the age in this world. false: the saved age is used as is.
	public bool AgeFollowsBirthDate = true;

	// Flavour: a mood memory of the previous life for a while after arriving.
	public bool PastLifeMemory = true;

	public InheritProfile Shared = new InheritProfile();

	// Saved colonists (by soul id) that use their own profile instead of Shared.
	public Dictionary<string, InheritProfile> Overrides = new Dictionary<string, InheritProfile>();

	// Files that an export never overwrites. Data about files, so "reset to defaults" keeps it.
	public HashSet<string> Protected = new HashSet<string>();

	public InheritProfile ProfileFor(string soulId)
	{
		if (soulId != null && Overrides.TryGetValue(soulId, out InheritProfile own) && own != null)
		{
			return own;
		}
		return Shared;
	}

	public bool HasOverride(string soulId) => soulId != null && Overrides.ContainsKey(soulId);

	public void ResetToDefaults()
	{
		MtbDays = DefaultMtbDays;
		GraceDays = DefaultGraceDays;
		Weights = (int[])DefaultWeights.Clone();
		AgeFollowsBirthDate = true;
		PastLifeMemory = true;
		Shared = new InheritProfile();
		Overrides.Clear();
	}

	public override void ExposeData()
	{
		Scribe_Values.Look(ref MtbDays, "mtbDays", DefaultMtbDays);
		Scribe_Values.Look(ref GraceDays, "graceDays", DefaultGraceDays);
		List<int> weights = new List<int>(Weights);
		Scribe_Collections.Look(ref weights, "weights", LookMode.Value);
		Scribe_Values.Look(ref AgeFollowsBirthDate, "ageFollowsBirthDate", true);
		Scribe_Values.Look(ref PastLifeMemory, "pastLifeMemory", true);
		Scribe_Deep.Look(ref Shared, "shared");
		Scribe_Collections.Look(ref Overrides, "overrides", LookMode.Value, LookMode.Deep);
		Scribe_Collections.Look(ref Protected, "protected", LookMode.Value);
		if (Scribe.mode == LoadSaveMode.LoadingVars)
		{
			Weights = (int[])DefaultWeights.Clone();
			if (weights != null)
			{
				for (int i = 0; i < Weights.Length && i < weights.Count; i++)
				{
					Weights[i] = weights[i];
				}
			}
			Shared ??= new InheritProfile();
			Overrides ??= new Dictionary<string, InheritProfile>();
			Protected ??= new HashSet<string>();
		}
	}
}

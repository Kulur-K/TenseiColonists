using System;
using System.Linq;
using RimWorld;
using Verse;

namespace TenseiColonists;

// The saved birth date is an absolute tick of the world it was exported from. It is kept as is, so the
// chronological age follows from it: (current absolute tick) - (birth tick). A negative age means the
// colonist is not born yet in this world. The biological age is kept as saved but capped at that age.
internal static class BirthDate
{
	private const long TicksPerYear = 3600000L;

	private static long? babyAgeLimitTicks;

	// Age at which a human leaves the baby stage (cannot walk before that).
	private static long BabyAgeLimitTicks
	{
		get
		{
			if (!babyAgeLimitTicks.HasValue)
			{
				long limit = 3 * TicksPerYear;
				LifeStageAge firstNonBaby = ThingDefOf.Human.race.lifeStageAges.FirstOrDefault((LifeStageAge a) => !a.def.developmentalStage.Baby());
				if (firstNonBaby != null)
				{
					limit = (long)(firstNonBaby.minAge * (float)TicksPerYear);
				}
				babyAgeLimitTicks = limit;
			}
			return babyAgeLimitTicks.Value;
		}
	}

	private static bool FollowsBirthDate => TenseiMod.Settings.AgeFollowsBirthDate;

	// Chronological age in this world. Negative: not born yet.
	private static long ChronologicalAge(SoulInfo info) => GenTicks.TicksAbs - info.birthAbsTicks;

	public static bool IsBorn(SoulInfo info) => !FollowsBirthDate || ChronologicalAge(info) >= 0;

	// The biological age the colonist will arrive with (see SyncAge).
	public static long ArrivalAgeTicks(SoulInfo info)
	{
		if (!FollowsBirthDate)
		{
			return info.bioAgeTicks;
		}
		return Math.Max(0L, Math.Min(info.bioAgeTicks, ChronologicalAge(info)));
	}

	public static bool IsBaby(SoulInfo info) => ArrivalAgeTicks(info) < BabyAgeLimitTicks;

	// Can this saved colonist appear in this world now? Unborn colonists never can; babies only when allowed.
	public static bool IsEligible(SoulInfo info, bool allowBabies)
	{
		return IsBorn(info) && (allowBabies || !IsBaby(info));
	}

	// The game only gives an adulthood backstory from this biological age (PawnBioAndNameGenerator).
	private const int AdulthoodBackstoryMinAge = 20;

	// The colonist arrives younger than the age their adulthood backstory needs: drop it, drop the traits it
	// forced, and regenerate skills and passions from what is left (childhood backstory, remaining traits).
	private static void Rejuvenate(Pawn pawn)
	{
		BackstoryDef adulthood = pawn.story?.Adulthood;
		if (adulthood == null)
		{
			return;
		}
		if (adulthood.forcedTraits != null && pawn.story.traits != null)
		{
			foreach (BackstoryTrait forced in adulthood.forcedTraits)
			{
				Trait trait = pawn.story.traits.allTraits.FirstOrDefault((Trait t) => t.def == forced.def && t.Degree == forced.degree && t.sourceGene == null);
				if (trait != null)
				{
					pawn.story.traits.RemoveTrait(trait, true);
				}
			}
		}
		pawn.story.Adulthood = null;
		InheritFilter.RegenerateSkills(pawn);
		TLog.Debug($"{pawn.LabelShort}: younger than an adulthood allows; backstory dropped, skills regenerated");
	}

	public static void SyncAge(Pawn pawn)
	{
		if (pawn?.ageTracker == null)
		{
			return;
		}
		if (!FollowsBirthDate)
		{
			return;
		}
		// Arrive with the saved biological age, but never older than the age the birth date gives in this world.
		long chronologicalAge = Math.Max(0L, GenTicks.TicksAbs - pawn.ageTracker.BirthAbsTicks);
		if (pawn.ageTracker.AgeBiologicalTicks > chronologicalAge)
		{
			pawn.ageTracker.AgeBiologicalTicks = chronologicalAge;
			if (pawn.ageTracker.AgeBiologicalYears < AdulthoodBackstoryMinAge)
			{
				Rejuvenate(pawn);
			}
		}
		TLog.Debug($"{pawn.LabelShort}: arrives at biological age {pawn.ageTracker.AgeBiologicalYears}");
	}
}

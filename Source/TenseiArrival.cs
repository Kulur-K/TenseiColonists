using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace TenseiColonists;

// Picks a saved colonist and an arrival pattern, prepares the pawn and starts the incident or quest.
// The pawn is handed to the incident worker or quest node through Pending.
public static class TenseiArrival
{
	private static Pawn pending;

	public static bool HasPending => pending != null;

	public static Pawn TakePending()
	{
		Pawn p = pending;
		pending = null;
		return p;
	}

	// Files that failed to load in this session are not tried again until the game restarts.
	private static readonly HashSet<string> broken = new HashSet<string>();

	public static bool IsBroken(string soulId) => broken.Contains(soulId);

	public static void MarkBroken(string soulId) => broken.Add(soulId);

	public static List<SoulInfo> Candidates(bool allowBabies)
	{
		TenseiWorld w = TenseiWorld.Current;
		if (w == null)
		{
			return new List<SoulInfo>();
		}
		Dictionary<string, Pawn> present = TenseiWorld.PawnsBySoul();
		return SoulArchive.Souls.Where((SoulInfo s) => w.IsEnabled(s.soulId) && !broken.Contains(s.soulId) && w.StatusOf(s, present) == SoulStatus.Waiting && BirthDate.IsEligible(s, allowBabies)).ToList();
	}

	// forcedPattern / forcedSoul come from the "arrive now" button; the timer passes neither.
	public static bool TryArrive(ArrivalPattern? forcedPattern, SoulInfo forcedSoul)
	{
		Map map = Find.RandomPlayerHomeMap ?? Find.AnyPlayerHomeMap;
		if (map == null || TenseiWorld.Current == null)
		{
			return false;
		}
		SoulInfo soul = forcedSoul;
		ArrivalPattern pattern;
		if (soul != null)
		{
			bool baby = BirthDate.IsBaby(soul);
			pattern = forcedPattern ?? PickPattern(adultsAvailable: !baby, babiesAvailable: baby) ?? ArrivalPattern.DropPod;
			if (baby && !pattern.AllowsBabies())
			{
				pattern = ArrivalPattern.DropPod;
			}
		}
		else
		{
			List<SoulInfo> all = Candidates(allowBabies: true);
			List<SoulInfo> adults = all.Where((SoulInfo s) => !BirthDate.IsBaby(s)).ToList();
			ArrivalPattern? picked = forcedPattern ?? PickPattern(adults.Count > 0, all.Count > adults.Count);
			if (picked == null)
			{
				return false;
			}
			pattern = picked.Value;
			List<SoulInfo> pool = pattern.AllowsBabies() ? all : adults;
			if (pool.Count == 0)
			{
				return false;
			}
			soul = pool.RandomElement();
		}
		Pawn pawn = PawnPreparer.Prepare(soul);
		if (pawn == null)
		{
			broken.Add(soul.soulId);
			Messages.Message("TC_LoadFailed".Translate(soul.DisplayName), MessageTypeDefOf.RejectInput, historical: false);
			return false;
		}
		TLog.Debug("Arrival: " + soul.DisplayName + " by " + pattern);
		foreach (ArrivalPattern attempt in Attempts(pattern, BirthDate.IsBaby(soul)))
		{
			pending = pawn;
			bool ok = false;
			try
			{
				ok = Execute(attempt, map);
			}
			catch (Exception ex)
			{
				TLog.Error("Arrival by " + attempt + " failed: " + ex);
			}
			bool used = pending == null;
			pending = null;
			if (ok && used)
			{
				// Relations only now: a pawn that never arrives must not leave half-made relations behind.
				try
				{
					Relations.Apply(pawn, soul, TenseiMod.Settings.ProfileFor(soul.soulId));
				}
				catch (Exception ex)
				{
					TLog.Error("Restoring relations failed: " + ex);
				}
				TenseiWorld.Current.AddRecord(soul.soulId, pawn);
				return true;
			}
			if (used)
			{
				// The pattern took the pawn but then failed; it may be half-placed somewhere. Do not reuse it.
				break;
			}
		}
		if (!pawn.Discarded && !pawn.Spawned)
		{
			if (pawn.IsWorldPawn())
			{
				Find.WorldPawns.RemovePawn(pawn);
			}
			pawn.Discard(silentlyRemoveReferences: true);
		}
		return false;
	}

	private static IEnumerable<ArrivalPattern> Attempts(ArrivalPattern first, bool baby)
	{
		yield return first;
		if (!baby && first != ArrivalPattern.Wanderer)
		{
			yield return ArrivalPattern.Wanderer;
		}
		if (first != ArrivalPattern.DropPod)
		{
			yield return ArrivalPattern.DropPod;
		}
	}

	private static ArrivalPattern? PickPattern(bool adultsAvailable, bool babiesAvailable)
	{
		int[] weights = TenseiMod.Settings.Weights;
		List<ArrivalPattern> options = new List<ArrivalPattern>();
		for (int i = 0; i < ArrivalPatternExt.Count; i++)
		{
			ArrivalPattern p = (ArrivalPattern)i;
			if (weights[i] > 0 && (adultsAvailable || (babiesAvailable && p.AllowsBabies())))
			{
				options.Add(p);
			}
		}
		if (options.Count == 0)
		{
			return null;
		}
		return options.RandomElementByWeight((ArrivalPattern p) => weights[(int)p]);
	}

	private static bool Execute(ArrivalPattern pattern, Map map)
	{
		switch (pattern)
		{
		case ArrivalPattern.Chased:
			return StartQuest(TC_DefOf.TC_Quest_Chased);
		case ArrivalPattern.Prisoner:
			return StartQuest(TC_DefOf.TC_Quest_Prisoner);
		case ArrivalPattern.Refugee:
			return StartQuest(TC_DefOf.TC_Quest_Refugee);
		case ArrivalPattern.WildMan:
			return RunIncident(TC_DefOf.TC_WildMan, map);
		case ArrivalPattern.DropPod:
			return RunIncident(TC_DefOf.TC_DropPod, map);
		default:
			return RunIncident(TC_DefOf.TC_Wanderer, map);
		}
	}

	private static bool StartQuest(QuestScriptDef script)
	{
		Quest quest = QuestUtility.GenerateQuestAndMakeAvailable(script, StorytellerUtility.DefaultThreatPointsNow(Find.AnyPlayerHomeMap));
		if (quest == null)
		{
			return false;
		}
		if (!quest.hidden)
		{
			QuestUtility.SendLetterQuestAvailable(quest);
		}
		return true;
	}

	private static bool RunIncident(IncidentDef def, Map map)
	{
		IncidentParms parms = StorytellerUtility.DefaultParmsNow(def.category, map);
		parms.forced = true;
		return def.Worker.TryExecute(parms);
	}
}

using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace TenseiColonists;

// Walks in from the map edge and joins at once.
public class IncidentWorker_TenseiWanderer : IncidentWorker_WandererJoin
{
	protected override bool CanFireNowSub(IncidentParms parms) => TenseiArrival.HasPending && base.CanFireNowSub(parms);

	public override Pawn GeneratePawn(Map map)
	{
		Pawn pawn = TenseiArrival.TakePending();
		if (pawn.Faction != Faction.OfPlayer)
		{
			pawn.SetFaction(Faction.OfPlayer);
		}
		return pawn;
	}
}

// Comes in as a wild man (feral child when young): tame or capture to recruit.
public class IncidentWorker_TenseiWildMan : IncidentWorker
{
	protected override bool CanFireNowSub(IncidentParms parms)
	{
		return TenseiArrival.HasPending && parms.target is Map map && TryFindEntryCell(map, out _);
	}

	protected override bool TryExecuteWorker(IncidentParms parms)
	{
		Map map = (Map)parms.target;
		if (!TryFindEntryCell(map, out IntVec3 cell))
		{
			return false;
		}
		Pawn pawn = TenseiArrival.TakePending();
		pawn.kindDef = PawnKindDefOf.WildMan;
		if (pawn.Faction != null)
		{
			pawn.SetFaction(null);
		}
		GenSpawn.Spawn(pawn, cell, map);
		TaggedString title = def.letterLabel.Formatted(pawn.Named("PAWN")).AdjustedFor(pawn).CapitalizeFirst();
		TaggedString text = def.letterText.Formatted(pawn.Named("PAWN")).AdjustedFor(pawn).CapitalizeFirst();
		PawnRelationUtility.TryAppendRelationsWithColonistsInfo(ref text, ref title, pawn);
		SendStandardLetter(title, text, def.letterDef, parms, pawn);
		return true;
	}

	private static bool TryFindEntryCell(Map map, out IntVec3 cell)
	{
		return CellFinder.TryFindRandomEdgeCellWith((IntVec3 c) => map.reachability.CanReachColony(c), map, CellFinder.EdgeRoadChance_Ignore, out cell);
	}
}

// Falls from the sky in a drop pod and joins. The only way a baby can arrive.
public class IncidentWorker_TenseiDropPod : IncidentWorker
{
	protected override bool CanFireNowSub(IncidentParms parms) => TenseiArrival.HasPending && parms.target is Map;

	protected override bool TryExecuteWorker(IncidentParms parms)
	{
		Map map = (Map)parms.target;
		IntVec3 spot = DropCellFinder.RandomDropSpot(map);
		Pawn pawn = TenseiArrival.TakePending();
		pawn.SetFaction(Faction.OfPlayer);
		DropPodUtility.DropThingsNear(spot, map, new List<Thing> { pawn }, 110, canInstaDropDuringInit: false, leaveSlag: false, canRoofPunch: false, forbid: false);
		TaggedString title = def.letterLabel.Formatted(pawn.Named("PAWN")).AdjustedFor(pawn).CapitalizeFirst();
		TaggedString text = def.letterText.Formatted(pawn.Named("PAWN")).AdjustedFor(pawn).CapitalizeFirst();
		PawnRelationUtility.TryAppendRelationsWithColonistsInfo(ref text, ref title, pawn);
		SendStandardLetter(title, text, def.letterDef, parms, new TargetInfo(spot, map));
		return true;
	}
}

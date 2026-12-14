using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace TenseiColonists;

public enum SoulStatus
{
	Waiting,
	Unborn,
	Offered,
	InWorld,
	Arrived,
	// Saved from this very world and no longer alive here: coming back would make death meaningless.
	Native
}

public class ArrivalRecord : IExposable
{
	public string soulId;
	public Pawn pawn;
	public bool joined;

	public void ExposeData()
	{
		Scribe_Values.Look(ref soulId, "soulId");
		Scribe_References.Look(ref pawn, "pawn");
		Scribe_Values.Look(ref joined, "joined", false);
	}
}

// Per-world state: who may arrive here, and who already did.
public class TenseiWorld : WorldComponent
{
	private const int CheckInterval = 2500;

	public HashSet<string> Enabled = new HashSet<string>();

	public List<ArrivalRecord> Records = new List<ArrivalRecord>();

	public TenseiWorld(World world) : base(world)
	{
	}

	public static TenseiWorld Current => Find.World?.GetComponent<TenseiWorld>();

	public bool IsEnabled(string soulId) => Enabled.Contains(soulId);

	public void SetEnabled(string soulId, bool on)
	{
		if (on)
		{
			Enabled.Add(soulId);
		}
		else
		{
			Enabled.Remove(soulId);
		}
	}

	public ArrivalRecord RecordOf(string soulId) => Records.FirstOrDefault((ArrivalRecord r) => r.soulId == soulId);

	// The id under which a pawn of this world is (or would be) saved. A colonist who came from an earlier
	// life keeps that life's id, so exporting them again updates the same file.
	public static string SoulIdOf(Pawn pawn)
	{
		TenseiWorld w = Current;
		ArrivalRecord record = w?.Records.FirstOrDefault((ArrivalRecord r) => r.pawn == pawn);
		if (record != null)
		{
			return record.soulId;
		}
		int worldKey = Find.World?.info?.persistentRandomValue ?? 0;
		return "w" + worldKey.ToString("x8") + "_" + pawn.ThingID;
	}

	// Living pawns of this world by soul id: arrivals, and the colony's own people (who may have been exported).
	public static bool IsFromThisWorld(string soulId)
	{
		int worldKey = Find.World?.info?.persistentRandomValue ?? 0;
		return soulId != null && soulId.StartsWith("w" + worldKey.ToString("x8") + "_");
	}

	public static Dictionary<string, Pawn> PawnsBySoul()
	{
		Dictionary<string, Pawn> result = new Dictionary<string, Pawn>();
		TenseiWorld w = Current;
		if (w == null)
		{
			return result;
		}
		foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists)
		{
			result[SoulIdOf(p)] = p;
		}
		foreach (ArrivalRecord r in w.Records)
		{
			if (r.pawn != null && !r.pawn.Dead && !r.pawn.Discarded)
			{
				result[r.soulId] = r.pawn;
			}
		}
		return result;
	}

	public SoulStatus StatusOf(SoulInfo info, Dictionary<string, Pawn> present)
	{
		ArrivalRecord record = RecordOf(info.soulId);
		if (record != null)
		{
			if (!record.joined)
			{
				return SoulStatus.Offered;
			}
			return present.TryGetValue(info.soulId, out Pawn p) && p.Faction == Faction.OfPlayer ? SoulStatus.InWorld : SoulStatus.Arrived;
		}
		if (present.ContainsKey(info.soulId))
		{
			return SoulStatus.InWorld;
		}
		if (IsFromThisWorld(info.soulId))
		{
			return SoulStatus.Native;
		}
		if (!BirthDate.IsBorn(info))
		{
			return SoulStatus.Unborn;
		}
		return SoulStatus.Waiting;
	}

	public void AddRecord(string soulId, Pawn pawn, bool? joined = null)
	{
		Records.RemoveAll((ArrivalRecord r) => r.soulId == soulId);
		Records.Add(new ArrivalRecord { soulId = soulId, pawn = pawn, joined = joined ?? pawn.Faction == Faction.OfPlayer });
	}

	public override void WorldComponentTick()
	{
		int ticks = Find.TickManager.TicksGame;
		if (ticks % CheckInterval != 0)
		{
			return;
		}
		UpdateRecords();
		TenseiSettings s = TenseiMod.Settings;
		if (ticks < s.GraceDays * GenDate.TicksPerDay)
		{
			return;
		}
		if (Rand.MTBEventOccurs(s.MtbDays, GenDate.TicksPerDay, CheckInterval))
		{
			TenseiArrival.TryArrive(null, null);
		}
	}

	// An offered colonist who joined stays arrived for good. One who never made it (quest declined or failed,
	// killed, wandered off the map) goes back to waiting and may come again later.
	private void UpdateRecords()
	{
		for (int i = Records.Count - 1; i >= 0; i--)
		{
			ArrivalRecord r = Records[i];
			if (r.joined)
			{
				continue;
			}
			if (r.pawn != null && !r.pawn.Dead && !r.pawn.Discarded && r.pawn.Faction == Faction.OfPlayer)
			{
				r.joined = true;
			}
			else if (r.pawn == null || r.pawn.Dead || r.pawn.Discarded || r.pawn.Destroyed || (r.pawn.IsWorldPawn() && !QuestUtility.IsReservedByQuestOrQuestBeingGenerated(r.pawn)))
			{
				TLog.Debug("Back to waiting: " + r.soulId);
				Records.RemoveAt(i);
			}
		}
	}

	public override void ExposeData()
	{
		List<string> enabled = Enabled.ToList();
		Scribe_Collections.Look(ref enabled, "enabled", LookMode.Value);
		Scribe_Collections.Look(ref Records, "records", LookMode.Deep);
		if (Scribe.mode == LoadSaveMode.LoadingVars)
		{
			Enabled = new HashSet<string>(enabled ?? new List<string>());
		}
		if (Scribe.mode == LoadSaveMode.PostLoadInit)
		{
			Records ??= new List<ArrivalRecord>();
			// A pawn the game threw away while we were not looking is gone for good.
			Records.RemoveAll((ArrivalRecord r) => r == null || (!r.joined && r.pawn == null));
		}
	}
}

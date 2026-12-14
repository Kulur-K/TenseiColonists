using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace TenseiColonists;

// Turns a saved pawn into one that can live in this world.
internal static class PawnPreparer
{
	public static Pawn Prepare(SoulInfo info)
	{
		InheritProfile profile = TenseiMod.Settings.ProfileFor(info.soulId);
		Pawn pawn = SoulArchive.LoadRaw(info, profile.Skills ? null : PawnXmlSanitizer.ClearExpertise);
		if (pawn == null)
		{
			return null;
		}
		XElement xml = SoulArchive.ReadPawnElement(info);
		Step("ids", () => GiveNewIds(pawn));
		Step("old world links", () => CutOldWorldLinks(pawn));
		Step("royal title", () => RestoreTitle(pawn, xml, profile));
		Step("age", () => BirthDate.SyncAge(pawn));
		InheritFilter.Apply(pawn, profile, info.rjwSexperience);
		Step("ideoligion", () => InheritFilter.AssignIdeology(pawn, profile));
		if (TenseiMod.Settings.PastLifeMemory)
		{
			Step("past life memory", () => pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(TC_DefOf.TC_PastLifeMemory));
		}
		return pawn;
	}

	private static void Step(string label, Action action)
	{
		try
		{
			action();
		}
		catch (Exception ex)
		{
			TLog.Error("Preparing the colonist failed at '" + label + "': " + ex);
		}
	}

	// Ids come from the old world and may already be taken here.
	private static void GiveNewIds(Pawn pawn)
	{
		Renumber(pawn);
		if (pawn.apparel != null)
		{
			pawn.apparel.WornApparel.ForEach(Renumber);
		}
		if (pawn.equipment != null)
		{
			pawn.equipment.AllEquipmentListForReading.ForEach(Renumber);
		}
		if (pawn.inventory != null)
		{
			foreach (Thing t in pawn.inventory.innerContainer)
			{
				Renumber(t);
			}
		}
		if (pawn.health?.hediffSet != null)
		{
			foreach (Hediff h in pawn.health.hediffSet.hediffs)
			{
				h.loadID = Find.UniqueIDsManager.GetNextHediffID();
			}
		}
		if (pawn.genes != null)
		{
			foreach (Gene g in pawn.genes.GenesListForReading)
			{
				g.loadID = Find.UniqueIDsManager.GetNextGeneID();
			}
		}
		if (pawn.abilities != null)
		{
			foreach (Ability a in pawn.abilities.abilities)
			{
				a.Id = Find.UniqueIDsManager.GetNextAbilityID();
			}
		}
	}

	private static void Renumber(Thing t)
	{
		if (t != null && t.def.HasThingIDNumber)
		{
			t.thingIDNumber = -1;
			ThingIDMaker.GiveIDTo(t);
		}
	}

	// References into the old world could not be resolved and are null now. Drop what holds them.
	private static void CutOldWorldLinks(Pawn pawn)
	{
		pawn.relations?.DirectRelations.Clear();
		if (pawn.jobs != null)
		{
			pawn.jobs = new Pawn_JobTracker(pawn);
		}
		if (pawn.ownership != null)
		{
			pawn.ownership = new Pawn_Ownership(pawn);
		}
		if (pawn.mindState != null)
		{
			pawn.mindState.duty = null;
		}
		// A former slave or prisoner of the old colony arrives free.
		if (pawn.guest != null && pawn.guest.GuestStatus != GuestStatus.Guest)
		{
			pawn.guest.SetGuestStatus(null);
		}
		MemoryThoughtHandler memories = pawn.needs?.mood?.thoughts?.memories;
		if (memories != null)
		{
			foreach (Thought_Memory m in memories.Memories.Where((Thought_Memory m) => m is Thought_MemorySocial && m.otherPawn == null).ToList())
			{
				memories.RemoveMemory(m);
			}
		}
	}

	// Royal titles point at the old world's empire. Give the colonist a fresh tracker and, if titles are
	// inherited, the saved title and favor with a royal faction of this world.
	private static void RestoreTitle(Pawn pawn, XElement xml, InheritProfile profile)
	{
		if (pawn.royalty == null)
		{
			return;
		}
		pawn.royalty = new Pawn_RoyaltyTracker(pawn);
		if (!profile.Title || xml == null || !ModsConfig.RoyaltyActive)
		{
			return;
		}
		XElement royalty = xml.Element("royalty");
		string titleName = royalty?.Element("titles")?.Elements("li").Select((XElement li) => li.Element("def")?.Value).LastOrDefault((string d) => d != null);
		RoyalTitleDef title = titleName == null ? null : DefDatabase<RoyalTitleDef>.GetNamedSilentFail(titleName);
		Faction faction = Find.FactionManager.OfEmpire ?? Find.FactionManager.RandomRoyalFaction();
		if (faction == null)
		{
			return;
		}
		if (title != null)
		{
			pawn.royalty.SetTitle(faction, title, grantRewards: false, rewardsOnlyForNewestTitle: false, sendLetter: false);
			pawn.royalty.ResetPermitsAndPoints(faction, title);
		}
		string favorText = royalty?.Element("favor")?.Element("values")?.Elements("li").FirstOrDefault()?.Value;
		if (int.TryParse(favorText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int favor) && favor > 0)
		{
			pawn.royalty.SetFavor(faction, favor, notifyOnFavorChanged: false);
		}
	}
}

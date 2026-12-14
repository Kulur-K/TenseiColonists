using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace TenseiColonists;

// New game, "Create characters" page: a saved colonist can take the place of a starting colonist.
// They keep their soul id, so relations with colonists who arrive later are restored as usual.
internal static class StartingSouls
{
	private static List<Pawn> StartingPawns => Find.GameInitData?.startingAndOptionalPawns;

	public static string SoulOf(Pawn pawn)
	{
		if (pawn == null)
		{
			return null;
		}
		return TenseiWorld.Current?.Records.FirstOrDefault((ArrivalRecord r) => r.pawn == pawn)?.soulId;
	}

	// Records of starting colonists that were replaced again (randomized, another soul picked) are dropped.
	public static void CleanRecords()
	{
		TenseiWorld w = TenseiWorld.Current;
		List<Pawn> pawns = StartingPawns;
		if (w == null || pawns == null)
		{
			return;
		}
		w.Records.RemoveAll((ArrivalRecord r) => !r.joined && (r.pawn == null || !pawns.Contains(r.pawn)));
	}

	public static List<SoulInfo> Candidates()
	{
		TenseiWorld w = TenseiWorld.Current;
		if (w == null)
		{
			return new List<SoulInfo>();
		}
		CleanRecords();
		SoulArchive.Refresh();
		Dictionary<string, Pawn> present = TenseiWorld.PawnsBySoul();
		return SoulArchive.Souls.Where((SoulInfo s) => !TenseiArrival.IsBroken(s.soulId) && w.StatusOf(s, present) == SoulStatus.Waiting).OrderBy((SoulInfo s) => s.DisplayName).ToList();
	}

	public static bool Place(int index, SoulInfo soul)
	{
		List<Pawn> pawns = StartingPawns;
		TenseiWorld w = TenseiWorld.Current;
		if (pawns == null || w == null || index < 0 || index >= pawns.Count)
		{
			return false;
		}
		Pawn pawn = PawnPreparer.Prepare(soul);
		if (pawn == null)
		{
			TenseiArrival.MarkBroken(soul.soulId);
			Messages.Message("TC_LoadFailed".Translate(soul.DisplayName), MessageTypeDefOf.RejectInput, historical: false);
			return false;
		}
		try
		{
			if (pawn.Faction != Faction.OfPlayer)
			{
				pawn.SetFactionDirect(Faction.OfPlayer);
			}
			if (pawn.relations != null)
			{
				pawn.relations.everSeenByPlayer = true;
			}
			PawnComponentsUtility.AddComponentsForSpawn(pawn);
			pawn.workSettings?.EnableAndInitialize();
		}
		catch (Exception ex)
		{
			TLog.Error("Preparing starting colonist " + soul.DisplayName + " failed: " + ex);
		}
		Discard(pawns[index]);
		pawns[index] = pawn;
		try
		{
			StartingPawnUtility.GeneratePossessions(pawn);
		}
		catch (Exception ex)
		{
			TLog.Warn("Starting possessions for " + soul.DisplayName + " failed: " + ex.Message);
		}
		CleanRecords();
		try
		{
			Relations.Apply(pawn, soul, TenseiMod.Settings.ProfileFor(soul.soulId));
		}
		catch (Exception ex)
		{
			TLog.Error("Restoring relations failed: " + ex);
		}
		// Not "joined" yet: if this colonist is left behind or replaced, the soul goes back to waiting.
		w.AddRecord(soul.soulId, pawn, joined: false);
		return true;
	}

	// The same clean-up the game does when it rerolls a starting colonist.
	private static void Discard(Pawn old)
	{
		if (old == null)
		{
			return;
		}
		try
		{
			PawnUtility.TryDestroyStartingColonistFamily(old);
			old.relations?.ClearAllRelations();
			PawnComponentsUtility.RemoveComponentsOnDespawned(old);
			Find.WorldPawns.PassToWorld(old, PawnDiscardDecideMode.Discard);
		}
		catch (Exception ex)
		{
			TLog.Warn("Discarding the replaced starting colonist failed: " + ex.Message);
		}
		Find.GameInitData.startingPossessions.Remove(old);
	}
}

[HarmonyPatch(typeof(Page_ConfigureStartingPawns), nameof(Page_ConfigureStartingPawns.DoWindowContents))]
internal static class Patch_ConfigureStartingPawns_Draw
{
	private static readonly AccessTools.FieldRef<Page_ConfigureStartingPawns, int> CurIndex = AccessTools.FieldRefAccess<Page_ConfigureStartingPawns, int>("curPawnIndex");

	private static void Postfix(Page_ConfigureStartingPawns __instance, Rect rect)
	{
		if (TenseiWorld.Current == null || Find.GameInitData == null)
		{
			return;
		}
		try
		{
			// In the title row, between the page title and the apparel checkboxes: the bottom row is often full of
			// other mods' buttons. (The rect we get was already shrunk by the page, so use the window top, y = 0.)
			Rect button = new Rect(rect.x + rect.width / 2f - 80f, 0f, 160f, 32f);
			int index = CurIndex(__instance);
			Text.Font = GameFont.Small;
			if (Widgets.ButtonText(button, "TC_PickSoul".Translate()))
			{
				Find.WindowStack.Add(new Dialog_PickStartingSoul(index));
			}
			TooltipHandler.TipRegion(button, "TC_PickSoul_Tip".Translate());
			List<Pawn> pawns = Find.GameInitData.startingAndOptionalPawns;
			string soul = index >= 0 && index < pawns.Count ? StartingSouls.SoulOf(pawns[index]) : null;
			if (soul != null)
			{
				Rect label = new Rect(button.xMax + 8f, button.y, 120f, button.height);
				using (new TextBlock(GameFont.Tiny, TextAnchor.MiddleLeft, TexTC.InWorld))
				{
					Widgets.Label(label, "TC_PickSoul_Current".Translate());
				}
			}
		}
		catch (Exception ex)
		{
			TLog.Error("Drawing the reborn colonist button failed: " + ex);
		}
	}
}

// Randomizing a reborn starting colonist throws them away: ask first.
[HarmonyPatch(typeof(StartingPawnUtility), nameof(StartingPawnUtility.RandomizePawn))]
internal static class Patch_StartingPawnUtility_RandomizePawn
{
	private static bool confirmed;

	private static bool Prefix(int pawnIndex)
	{
		if (confirmed)
		{
			return true;
		}
		List<Pawn> pawns = Find.GameInitData?.startingAndOptionalPawns;
		if (pawns == null || pawnIndex < 0 || pawnIndex >= pawns.Count || StartingSouls.SoulOf(pawns[pawnIndex]) == null)
		{
			return true;
		}
		Pawn pawn = pawns[pawnIndex];
		Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("TC_RandomizeTensei".Translate(pawn.LabelShort), delegate
		{
			confirmed = true;
			try
			{
				StartingPawnUtility.RandomizePawn(pawnIndex);
			}
			finally
			{
				confirmed = false;
			}
			StartingSouls.CleanRecords();
		}, destructive: true));
		return false;
	}
}

internal class Dialog_PickStartingSoul : Window
{
	private readonly int index;

	private readonly List<SoulInfo> souls;

	private readonly QuickSearchWidget search = new QuickSearchWidget();

	private Vector2 scroll;

	public override Vector2 InitialSize => new Vector2(560f, 640f);

	public Dialog_PickStartingSoul(int index)
	{
		this.index = index;
		souls = StartingSouls.Candidates();
		doCloseX = true;
		closeOnClickedOutside = true;
		absorbInputAroundWindow = true;
	}

	public override void DoWindowContents(Rect inRect)
	{
		Text.Font = GameFont.Medium;
		Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 30f, 34f), "TC_PickSoul_Title".Translate());
		Text.Font = GameFont.Small;
		float y = inRect.y + 40f;
		search.OnGUI(new Rect(inRect.x, y, inRect.width, QuickSearchWidget.WidgetHeight));
		y += QuickSearchWidget.WidgetHeight + 8f;
		List<SoulInfo> shown = souls.Where((SoulInfo s) => !search.filter.Active || search.filter.Matches(s.DisplayName) || search.filter.Matches(s.nameFull ?? "")).ToList();
		Rect outRect = new Rect(inRect.x, y, inRect.width, inRect.yMax - y);
		if (shown.Count == 0)
		{
			using (new TextBlock(GameFont.Small, Color.gray))
			{
				Widgets.Label(outRect, "TC_PickSoul_None".Translate());
			}
			return;
		}
		const float rowH = 44f;
		Rect view = new Rect(0f, 0f, outRect.width - 16f, shown.Count * rowH);
		Widgets.BeginScrollView(outRect, ref scroll, view);
		for (int i = 0; i < shown.Count; i++)
		{
			SoulInfo s = shown[i];
			Rect row = new Rect(0f, i * rowH, view.width, rowH - 2f);
			if (i % 2 == 1)
			{
				Widgets.DrawLightHighlight(row);
			}
			Widgets.DrawHighlightIfMouseover(row);
			Widgets.Label(new Rect(row.x + 6f, row.y + 2f, row.width - 12f, 24f), s.DisplayName.Truncate(row.width - 12f));
			using (new TextBlock(GameFont.Tiny, Color.gray))
			{
				string sub = ColonistsTab.GenderAgeLine(s) + "  " + ColonistsTab.XenotypeLabel(s);
				Widgets.Label(new Rect(row.x + 6f, row.y + 24f, row.width - 12f, 18f), sub.Truncate(row.width - 12f));
			}
			if (Widgets.ButtonInvisible(row))
			{
				if (StartingSouls.Place(index, s))
				{
					Close();
				}
			}
		}
		Widgets.EndScrollView();
	}
}

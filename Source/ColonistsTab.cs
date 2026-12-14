using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TenseiColonists;

// Export on the left, saved colonists in the middle, details of the selected one on the right.
internal class ColonistsTab
{
	private const float RowHeight = 26f;

	private readonly HashSet<Pawn> toExport = new HashSet<Pawn>();

	private Vector2 exportScroll;

	private Vector2 savedScroll;

	private Vector2 detailScroll;

	private string selectedId;

	// Rebuilt every two seconds: statuses need a look at every colonist of the world.
	private float cacheTime = -999f;

	private Dictionary<string, SoulStatus> statusCache = new Dictionary<string, SoulStatus>();

	private Dictionary<string, List<string>> missingModsCache = new Dictionary<string, List<string>>();

	private List<string> legacyCache = new List<string>();

	// Preview pawns, loaded on demand for the portrait. Never spawned, never in the world.
	private readonly Dictionary<string, Pawn> previews = new Dictionary<string, Pawn>();

	// Souls that are alive in this world right now: their portrait is drawn from the real pawn.
	private Dictionary<string, Pawn> livePawns = new Dictionary<string, Pawn>();

	private static TenseiSettings S => TenseiMod.Settings;

	private static bool InGame => Current.ProgramState == ProgramState.Playing && TenseiWorld.Current != null;

	public void OnClosed()
	{
		previews.Clear();
		livePawns.Clear();
		toExport.Clear();
		cacheTime = -999f;
	}

	public void Draw(Rect rect)
	{
		float gap = 10f;
		float leftW = rect.width * 0.27f;
		float midW = rect.width * 0.33f;
		Rect left = new Rect(rect.x, rect.y, leftW, rect.height);
		Rect mid = new Rect(left.xMax + gap, rect.y, midW, rect.height);
		Rect right = new Rect(mid.xMax + gap, rect.y, rect.xMax - mid.xMax - gap, rect.height);
		RefreshCache();
		DrawExport(left);
		DrawSaved(mid);
		DrawDetail(right);
	}

	private void RefreshCache()
	{
		if (Time.realtimeSinceStartup - cacheTime < 2f)
		{
			return;
		}
		cacheTime = Time.realtimeSinceStartup;
		SoulArchive.Refresh();
		legacyCache = SoulArchive.LegacyFilesNotImported();
		missingModsCache.Clear();
		foreach (SoulInfo s in SoulArchive.Souls)
		{
			missingModsCache[s.soulId] = SoulArchive.MissingMods(s);
		}
		statusCache.Clear();
		livePawns.Clear();
		if (!InGame)
		{
			return;
		}
		Dictionary<string, Pawn> present = TenseiWorld.PawnsBySoul();
		livePawns = present;
		foreach (SoulInfo s in SoulArchive.Souls)
		{
			statusCache[s.soulId] = TenseiWorld.Current.StatusOf(s, present);
		}
	}

	private void Invalidate() => cacheTime = -999f;

	private List<string> MissingMods(SoulInfo s)
	{
		return missingModsCache.TryGetValue(s.soulId, out List<string> list) ? list : new List<string>();
	}

	private static void Header(ref Rect rect, string label, string tip)
	{
		Rect r = new Rect(rect.x, rect.y, rect.width, 28f);
		Text.Font = GameFont.Medium;
		Widgets.Label(r, label);
		Text.Font = GameFont.Small;
		if (tip != null)
		{
			TooltipHandler.TipRegion(r, tip);
		}
		rect.yMin += 32f;
	}

	private static void Hint(Rect rect, string text)
	{
		Text.Font = GameFont.Tiny;
		GUI.color = TexTC.Muted;
		Widgets.Label(rect, text);
		GUI.color = Color.white;
		Text.Font = GameFont.Small;
	}

	// ------------------------------------------------------------ export

	private void DrawExport(Rect rect)
	{
		Header(ref rect, "TC_ExportList".Translate(), "TC_ExportList_Tip".Translate());
		if (!InGame)
		{
			Hint(rect, "TC_StartGameToExport".Translate());
			return;
		}
		List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists.Where((Pawn p) => p.RaceProps.Humanlike && p.Name != null).OrderBy((Pawn p) => p.LabelShort).ToList();
		toExport.RemoveWhere((Pawn p) => !pawns.Contains(p));
		Rect buttons = new Rect(rect.x, rect.yMax - 32f, rect.width, 30f);
		Rect listRect = new Rect(rect.x, rect.y, rect.width, rect.height - 66f);
		Rect selectRow = new Rect(rect.x, buttons.y - 30f, rect.width, 26f);
		Rect view = new Rect(0f, 0f, listRect.width - 16f, pawns.Count * RowHeight);
		Widgets.BeginScrollView(listRect, ref exportScroll, view);
		for (int i = 0; i < pawns.Count; i++)
		{
			Pawn p = pawns[i];
			Rect row = new Rect(0f, i * RowHeight, view.width, RowHeight);
			if (i % 2 == 1)
			{
				Widgets.DrawLightHighlight(row);
			}
			bool on = toExport.Contains(p);
			bool before = on;
			string label = p.LabelShort;
			if (p.IsSlave)
			{
				label += " " + "TC_SlaveMark".Translate();
			}
			if (!p.Spawned)
			{
				label += " " + "TC_AwayMark".Translate();
			}
			Widgets.CheckboxLabeled(row, label, ref on);
			if (on != before)
			{
				if (on)
				{
					toExport.Add(p);
				}
				else
				{
					toExport.Remove(p);
				}
			}
			if (SoulArchive.Find(TenseiWorld.SoulIdOf(p)) != null)
			{
				TooltipHandler.TipRegion(row, "TC_AlreadySaved_Tip".Translate());
			}
		}
		Widgets.EndScrollView();
		float half = (selectRow.width - 6f) / 2f;
		if (Widgets.ButtonText(new Rect(selectRow.x, selectRow.y, half, selectRow.height), "TC_SelectAll".Translate()))
		{
			toExport.UnionWith(pawns);
		}
		if (Widgets.ButtonText(new Rect(selectRow.x + half + 6f, selectRow.y, half, selectRow.height), "TC_SelectNone".Translate()))
		{
			toExport.Clear();
		}
		if (Widgets.ButtonText(buttons, "TC_Export".Translate(toExport.Count), active: toExport.Count > 0))
		{
			StartExport();
		}
		TooltipHandler.TipRegion(buttons, "TC_Export_Tip".Translate());
	}

	private void StartExport()
	{
		List<Pawn> chosen = toExport.ToList();
		List<Pawn> protectedPawns = chosen.Where((Pawn p) => S.Protected.Contains(TenseiWorld.SoulIdOf(p))).ToList();
		chosen.RemoveAll(protectedPawns.Contains);
		List<Pawn> existing = chosen.Where((Pawn p) => SoulArchive.Exists(TenseiWorld.SoulIdOf(p))).ToList();
		if (existing.Count == 0)
		{
			DoExport(chosen, protectedPawns);
			return;
		}
		string text = "TC_OverwriteConfirm".Translate() + "\n\n" + string.Join(", ", existing.Select((Pawn p) => p.LabelShort));
		Find.WindowStack.Add(new Dialog_MessageBox(text, "TC_Overwrite".Translate(), delegate
		{
			DoExport(chosen, protectedPawns);
		}, "TC_NewOnly".Translate(), delegate
		{
			DoExport(chosen.Except(existing).ToList(), protectedPawns);
		}, null, buttonADestructive: true));
	}

	private void DoExport(List<Pawn> pawns, List<Pawn> skipped)
	{
		List<string> done = new List<string>();
		foreach (Pawn p in pawns)
		{
			if (SoulArchive.Export(p, TenseiWorld.SoulIdOf(p)))
			{
				done.Add(p.LabelShort);
			}
		}
		string text = done.Count == 0 ? "TC_NothingExported".Translate().ToString() : "TC_Exported".Translate() + "\n" + string.Join(", ", done);
		if (skipped.Count > 0)
		{
			text += "\n\n" + "TC_ProtectedSkipped".Translate() + "\n" + string.Join(", ", skipped.Select((Pawn p) => p.LabelShort));
		}
		Find.WindowStack.Add(new Dialog_MessageBox(text));
		toExport.Clear();
		Invalidate();
	}

	// ------------------------------------------------------------ saved list

	private void DrawSaved(Rect rect)
	{
		List<SoulInfo> souls = SoulArchive.Souls;
		Header(ref rect, "TC_SavedList".Translate(souls.Count), "TC_SavedList_Tip".Translate());
		List<string> legacy = legacyCache;
		if (legacy.Count > 0)
		{
			Rect importRect = new Rect(rect.x, rect.y, rect.width, 28f);
			if (Widgets.ButtonText(importRect, "TC_ImportLegacy".Translate(legacy.Count)))
			{
				int imported = SoulArchive.ImportLegacy(out int failed);
				Messages.Message("TC_ImportedLegacy".Translate(imported, failed), failed > 0 ? MessageTypeDefOf.CautionInput : MessageTypeDefOf.TaskCompletion, historical: false);
				Invalidate();
			}
			TooltipHandler.TipRegion(importRect, "TC_ImportLegacy_Tip".Translate(SoulArchive.LegacyFolder));
			rect.yMin += 32f;
		}
		if (InGame)
		{
			float half = (rect.width - 6f) / 2f;
			Rect allOn = new Rect(rect.x, rect.y, half, 26f);
			Rect allOff = new Rect(rect.x + half + 6f, rect.y, half, 26f);
			if (Widgets.ButtonText(allOn, "TC_AllOn".Translate()))
			{
				souls.ForEach((SoulInfo s) => TenseiWorld.Current.SetEnabled(s.soulId, on: true));
			}
			if (Widgets.ButtonText(allOff, "TC_AllOff".Translate()))
			{
				souls.ForEach((SoulInfo s) => TenseiWorld.Current.SetEnabled(s.soulId, on: false));
			}
			TooltipHandler.TipRegion(allOn, "TC_AllOn_Tip".Translate());
			TooltipHandler.TipRegion(allOff, "TC_AllOff_Tip".Translate());
			rect.yMin += 30f;
		}
		if (souls.Count == 0)
		{
			Hint(rect, "TC_NoSaved".Translate());
			return;
		}
		Rect view = new Rect(0f, 0f, rect.width - 16f, souls.Count * RowHeight);
		Widgets.BeginScrollView(rect, ref savedScroll, view);
		int first = Mathf.Max(0, Mathf.FloorToInt(savedScroll.y / RowHeight));
		int last = Mathf.Min(souls.Count - 1, first + Mathf.CeilToInt(rect.height / RowHeight) + 1);
		for (int i = first; i <= last; i++)
		{
			DrawSavedRow(new Rect(0f, i * RowHeight, view.width, RowHeight), souls[i], i);
		}
		Widgets.EndScrollView();
	}

	private void DrawSavedRow(Rect row, SoulInfo s, int index)
	{
		if (index % 2 == 1)
		{
			Widgets.DrawLightHighlight(row);
		}
		if (s.soulId == selectedId)
		{
			Widgets.DrawHighlightSelected(row);
		}
		else
		{
			Widgets.DrawHighlightIfMouseover(row);
		}
		float x = row.x;
		SoulStatus status = statusCache.TryGetValue(s.soulId, out SoulStatus st) ? st : SoulStatus.Waiting;
		if (InGame && (status == SoulStatus.Waiting || status == SoulStatus.Unborn))
		{
			bool on = TenseiWorld.Current.IsEnabled(s.soulId);
			bool before = on;
			Widgets.Checkbox(new Vector2(x + 2f, row.y + 1f), ref on, 24f);
			if (on != before)
			{
				TenseiWorld.Current.SetEnabled(s.soulId, on);
			}
			TooltipHandler.TipRegion(new Rect(x, row.y, 28f, row.height), "TC_JoinToggle_Tip".Translate());
		}
		x += 30f;
		// Lock (protect from overwrite) on the far right, then the missing mods mark.
		Rect lockRect = new Rect(row.xMax - 24f, row.y + 1f, 24f, 24f);
		bool locked = S.Protected.Contains(s.soulId);
		if (Widgets.ButtonImage(lockRect, TexTC.Lock, locked ? TexTC.LockOn : TexTC.LockOff, TexTC.LockHover))
		{
			if (locked)
			{
				S.Protected.Remove(s.soulId);
			}
			else
			{
				S.Protected.Add(s.soulId);
			}
			S.Write();
		}
		TooltipHandler.TipRegion(lockRect, "TC_Protect_Tip".Translate());
		float right = lockRect.x - 4f;
		if (MissingMods(s).Count > 0)
		{
			Rect warn = new Rect(right - 20f, row.y + 3f, 20f, 20f);
			GUI.DrawTexture(warn, TexTC.Warning);
			TooltipHandler.TipRegion(warn, "TC_MissingMods_Tip".Translate());
			right = warn.x - 4f;
		}
		Rect nameRect = new Rect(x, row.y, right - x, row.height);
		GUI.color = StatusColor(s, status);
		Text.Anchor = TextAnchor.MiddleLeft;
		string name = s.DisplayName;
		if (InGame && status == SoulStatus.Waiting && !TenseiWorld.Current.IsEnabled(s.soulId))
		{
			name += " " + "TC_ExcludedMark".Translate();
		}
		if (S.HasOverride(s.soulId))
		{
			name += " *";
		}
		Widgets.Label(nameRect, name.Truncate(nameRect.width));
		Text.Anchor = TextAnchor.UpperLeft;
		GUI.color = Color.white;
		if (Widgets.ButtonInvisible(nameRect))
		{
			selectedId = s.soulId;
			detailScroll = Vector2.zero;
			SoundDefOf.Click.PlayOneShotOnCamera();
		}
	}

	private static Color StatusColor(SoulInfo s, SoulStatus status)
	{
		if (!InGame)
		{
			return Color.white;
		}
		switch (status)
		{
		case SoulStatus.InWorld:
			return TexTC.InWorld;
		case SoulStatus.Arrived:
		case SoulStatus.Native:
			return TexTC.Arrived;
		case SoulStatus.Offered:
			return TexTC.Offered;
		case SoulStatus.Unborn:
			return TexTC.Muted;
		default:
			return TenseiWorld.Current.IsEnabled(s.soulId) ? TexTC.Waiting : TexTC.Muted;
		}
	}

	// ------------------------------------------------------------ details

	private void DrawDetail(Rect rect)
	{
		SoulInfo s = selectedId == null ? null : SoulArchive.Find(selectedId);
		Widgets.DrawMenuSection(rect);
		rect = rect.ContractedBy(8f);
		if (s == null)
		{
			Hint(rect, "TC_SelectColonist".Translate());
			return;
		}
		Rect buttons = new Rect(rect.x, rect.yMax - 64f, rect.width, 64f);
		Rect body = new Rect(rect.x, rect.y, rect.width, rect.height - 70f);
		float viewHeight = 600f;
		Rect view = new Rect(0f, 0f, body.width - 16f, viewHeight);
		Widgets.BeginScrollView(body, ref detailScroll, view);
		float y = 0f;
		Rect portrait = new Rect(0f, 0f, 92f, 120f);
		DrawPortrait(portrait, s);
		float tx = portrait.xMax + 8f;
		float tw = view.width - tx;
		Text.Font = GameFont.Medium;
		Widgets.Label(new Rect(tx, 0f, tw, 30f), s.DisplayName.Truncate(tw));
		Text.Font = GameFont.Small;
		float ly = 30f;
		Line(tx, ref ly, tw, s.nameFull);
		Line(tx, ref ly, tw, GenderAgeLine(s));
		Line(tx, ref ly, tw, XenotypeLabel(s));
		if (InGame)
		{
			SoulStatus status = statusCache.TryGetValue(s.soulId, out SoulStatus st) ? st : SoulStatus.Waiting;
			GUI.color = StatusColor(s, status);
			Line(tx, ref ly, tw, ("TC_Status_" + status).Translate());
			GUI.color = Color.white;
		}
		y = Mathf.Max(portrait.yMax, ly) + 6f;
		Section(view.width, ref y, "TC_Traits".Translate(), TraitsText(s));
		Section(view.width, ref y, "TC_Skills".Translate(), SkillsText(s));
		Section(view.width, ref y, "TC_Origin".Translate(), OriginText(s));
		List<string> missing = MissingMods(s);
		if (missing.Count > 0)
		{
			GUI.color = TexTC.WarnText;
			Section(view.width, ref y, "TC_MissingMods".Translate(), string.Join(", ", missing.Take(8)) + (missing.Count > 8 ? " ..." : ""));
			GUI.color = Color.white;
		}
		else if (s.legacySource != null)
		{
			Section(view.width, ref y, "TC_MissingMods".Translate(), "TC_LegacyNoModInfo".Translate());
		}
		Section(view.width, ref y, "TC_InheritFor".Translate(), S.HasOverride(s.soulId) ? "TC_InheritOwn".Translate() : "TC_InheritShared".Translate());
		Widgets.EndScrollView();
		DrawDetailButtons(buttons, s);
	}

	private static void Line(float x, ref float y, float width, string text)
	{
		if (text.NullOrEmpty())
		{
			return;
		}
		Text.Font = GameFont.Tiny;
		float h = Text.CalcHeight(text, width);
		Widgets.Label(new Rect(x, y, width, h), text);
		Text.Font = GameFont.Small;
		y += h;
	}

	private static void Section(float width, ref float y, string title, string text)
	{
		Color c = GUI.color;
		GUI.color = Color.white;
		Widgets.Label(new Rect(0f, y, width, 24f), title);
		y += 22f;
		GUI.color = c;
		Text.Font = GameFont.Tiny;
		float h = Text.CalcHeight(text, width - 8f);
		Widgets.Label(new Rect(8f, y, width - 8f, h), text);
		Text.Font = GameFont.Small;
		y += h + 6f;
	}

	private void DrawPortrait(Rect rect, SoulInfo s)
	{
		Widgets.DrawBoxSolid(rect, new Color(0f, 0f, 0f, 0.25f));
		if (!InGame)
		{
			return;
		}
		if (!livePawns.TryGetValue(s.soulId, out Pawn pawn) && !previews.TryGetValue(s.soulId, out pawn))
		{
			pawn = SoulArchive.LoadRaw(s);
			previews[s.soulId] = pawn;
		}
		if (pawn == null)
		{
			return;
		}
		try
		{
			RenderTexture tex = PortraitsCache.Get(pawn, rect.size, Rot4.South);
			GUI.DrawTexture(rect, tex);
		}
		catch (Exception ex)
		{
			TLog.Debug("Portrait failed: " + ex.Message);
			previews[s.soulId] = null;
		}
	}

	internal static string GenderAgeLine(SoulInfo s)
	{
		string gender = Enum.TryParse(s.gender, out Gender g) ? g.GetLabel().CapitalizeFirst() : s.gender;
		string age = "TC_AgeYears".Translate(Mathf.FloorToInt(s.BioAgeYears));
		if (InGame && TenseiMod.Settings.AgeFollowsBirthDate)
		{
			int arrival = Mathf.FloorToInt(BirthDate.ArrivalAgeTicks(s) / (float)GenDate.TicksPerYear);
			if (!BirthDate.IsBorn(s))
			{
				age += " (" + "TC_NotBornYet".Translate() + ")";
			}
			else if (arrival != Mathf.FloorToInt(s.BioAgeYears))
			{
				age += " → " + "TC_AgeYears".Translate(arrival);
			}
		}
		return gender + ", " + age;
	}

	internal static string XenotypeLabel(SoulInfo s)
	{
		if (!s.xenotypeLabel.NullOrEmpty())
		{
			return s.xenotypeLabel;
		}
		XenotypeDef def = s.xenotype == null ? null : DefDatabase<XenotypeDef>.GetNamedSilentFail(s.xenotype);
		return def?.LabelCap ?? s.xenotype;
	}

	private static string TraitsText(SoulInfo s)
	{
		if (s.traits.NullOrEmpty())
		{
			return "-";
		}
		Gender gender = Enum.TryParse(s.gender, out Gender g) ? g : Gender.None;
		List<string> labels = new List<string>();
		foreach (string entry in s.traits)
		{
			string[] parts = entry.Split('|');
			TraitDef def = DefDatabase<TraitDef>.GetNamedSilentFail(parts[0]);
			int degree = parts.Length > 1 && int.TryParse(parts[1], out int d) ? d : 0;
			TraitDegreeData data = def?.degreeDatas.FirstOrDefault((TraitDegreeData x) => x.degree == degree) ?? def?.degreeDatas.FirstOrDefault();
			labels.Add(data != null ? data.GetLabelCapFor(gender) : parts[0]);
		}
		return string.Join(", ", labels);
	}

	private static string SkillsText(SoulInfo s)
	{
		if (s.skills.NullOrEmpty())
		{
			return "-";
		}
		var skills = s.skills.Select((string e) => e.Split('|')).Select((string[] p) => new
		{
			def = DefDatabase<SkillDef>.GetNamedSilentFail(p[0]),
			name = p[0],
			level = p.Length > 1 && int.TryParse(p[1], out int l) ? l : 0,
			passion = p.Length > 2 ? p[2] : "None",
			disabled = p.Length > 3 && p[3] == "x"
		}).Where(x => !x.disabled).OrderByDescending(x => x.level).Take(6);
		return string.Join("\n", skills.Select(x => (x.def?.LabelCap.ToString() ?? x.name) + " " + x.level + PassionMark(x.passion)));
	}

	private static string PassionMark(string passion)
	{
		switch (passion)
		{
		case "Minor":
		case "1":
			return " ●";
		case "Major":
		case "2":
			return " ●●";
		case "None":
		case "0":
		case null:
			return "";
		default:
			return " (" + passion + ")";
		}
	}

	private static string OriginText(SoulInfo s)
	{
		List<string> lines = new List<string>();
		if (s.legacySource != null)
		{
			lines.Add("TC_FromLegacy".Translate(s.legacySource));
		}
		if (!s.colonyName.NullOrEmpty() || !s.worldName.NullOrEmpty())
		{
			lines.Add("TC_ColonyWorld".Translate(s.colonyName ?? "?", s.worldName ?? "?"));
		}
		if (!s.exportedGameDate.NullOrEmpty())
		{
			lines.Add(s.exportedGameDate);
		}
		if (!s.exportedRealDate.NullOrEmpty())
		{
			lines.Add("TC_SavedOn".Translate(s.exportedRealDate) + (s.gameVersion.NullOrEmpty() ? "" : " (" + s.gameVersion + ")"));
		}
		return string.Join("\n", lines);
	}

	private void DrawDetailButtons(Rect rect, SoulInfo s)
	{
		float w = (rect.width - 6f) / 2f;
		Rect a = new Rect(rect.x, rect.y, w, 28f);
		Rect b = new Rect(rect.x + w + 6f, rect.y, w, 28f);
		Rect c = new Rect(rect.x, rect.y + 32f, w, 28f);
		Rect d = new Rect(rect.x + w + 6f, rect.y + 32f, w, 28f);
		SoulStatus status = statusCache.TryGetValue(s.soulId, out SoulStatus st) ? st : SoulStatus.Waiting;
		bool canArrive = InGame && status == SoulStatus.Waiting && BirthDate.IsBorn(s);
		// A test tool: only in development mode.
		if (Prefs.DevMode)
		{
			if (Widgets.ButtonText(a, "TC_ArriveNow".Translate(), active: canArrive))
			{
				Find.WindowStack.Add(new FloatMenu(ArriveOptions(s)));
			}
			TooltipHandler.TipRegion(a, "TC_ArriveNow_Tip".Translate());
		}
		if (Widgets.ButtonText(b, "TC_EditInherit".Translate()))
		{
			Find.WindowStack.Add(new Dialog_InheritProfile(s));
		}
		TooltipHandler.TipRegion(b, "TC_EditInherit_Tip".Translate());
		if (S.HasOverride(s.soulId) && Widgets.ButtonText(c, "TC_UseShared".Translate()))
		{
			S.Overrides.Remove(s.soulId);
			S.Write();
		}
		if (Widgets.ButtonText(d, "TC_Delete".Translate()))
		{
			Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("TC_DeleteConfirm".Translate(s.DisplayName), delegate
			{
				SoulArchive.Delete(s);
				previews.Remove(s.soulId);
				selectedId = null;
				S.Write();
				Invalidate();
			}, destructive: true));
		}
		TooltipHandler.TipRegion(d, "TC_Delete_Tip".Translate());
	}

	private List<FloatMenuOption> ArriveOptions(SoulInfo s)
	{
		bool baby = BirthDate.IsBaby(s);
		List<FloatMenuOption> options = new List<FloatMenuOption>();
		for (int i = 0; i < ArrivalPatternExt.Count; i++)
		{
			ArrivalPattern p = (ArrivalPattern)i;
			string label = p.LabelKey().Translate();
			if (baby && !p.AllowsBabies())
			{
				options.Add(new FloatMenuOption(label + " (" + "TC_BabyCannot".Translate() + ")", null));
				continue;
			}
			options.Add(new FloatMenuOption(label, delegate
			{
				if (TenseiArrival.TryArrive(p, s))
				{
					Find.WindowStack.TryRemove(typeof(Dialog_ModSettings));
				}
				else
				{
					Messages.Message("TC_ArriveFailed".Translate(s.DisplayName), MessageTypeDefOf.RejectInput, historical: false);
				}
				Invalidate();
			}));
		}
		return options;
	}
}

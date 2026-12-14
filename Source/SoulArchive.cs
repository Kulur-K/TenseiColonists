using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace TenseiColonists;

// The saved colonist files: <SaveData>/TenseiColonists/<soulId>.xml, each holding <info> and <pawn>.
public static class SoulArchive
{
	public const string RootElement = "TenseiColonist";
	public const string LegacyPrefix = "legacy_";

	private static List<SoulInfo> cache;

	public static string Folder => Path.Combine(GenFilePaths.SaveDataFolderPath, "TenseiColonists");

	// Files written by the VeteranColonist mod. Read only: they are copied, never changed.
	public static string LegacyFolder => Path.Combine(GenFilePaths.SaveDataFolderPath, "VeteranColonist");

	public static List<SoulInfo> Souls
	{
		get
		{
			if (cache == null)
			{
				Refresh();
			}
			return cache;
		}
	}

	public static SoulInfo Find(string soulId) => Souls.FirstOrDefault((SoulInfo s) => s.soulId == soulId);

	public static void Refresh()
	{
		cache = new List<SoulInfo>();
		try
		{
			if (!Directory.Exists(Folder))
			{
				return;
			}
			foreach (string path in Directory.GetFiles(Folder, "*.xml"))
			{
				SoulInfo info = ReadInfo(path);
				if (info != null)
				{
					cache.Add(info);
				}
			}
		}
		catch (Exception ex)
		{
			TLog.Warn("Could not list saved colonists: " + ex.Message);
		}
		cache.SortBy((SoulInfo s) => s.DisplayName ?? "");
	}

	private static SoulInfo ReadInfo(string path)
	{
		try
		{
			XElement infoElement = XmlHead.ReadFirstChild(path, "info");
			if (infoElement == null)
			{
				return null;
			}
			SoulInfo info = SoulInfo.FromXml(infoElement);
			info.filePath = path;
			if (info.soulId.NullOrEmpty())
			{
				info.soulId = Path.GetFileNameWithoutExtension(path);
			}
			return info;
		}
		catch (Exception ex)
		{
			TLog.Warn("Skipping unreadable file " + path + ": " + ex.Message);
			return null;
		}
	}

	public static string PathFor(string soulId) => Path.Combine(Folder, SafeFileName(soulId) + ".xml");

	private static string SafeFileName(string name)
	{
		foreach (char c in Path.GetInvalidFileNameChars())
		{
			name = name.Replace(c, '_');
		}
		return name;
	}

	public static bool Exists(string soulId) => File.Exists(PathFor(soulId));

	// ---------------------------------------------------------------- export

	public static bool Export(Pawn pawn, string soulId)
	{
		string path = PathFor(soulId);
		Directory.CreateDirectory(Folder);
		if (Scribe.mode != LoadSaveMode.Inactive)
		{
			TLog.Warn("Not saving " + pawn + ": the game is busy saving or loading (" + Scribe.mode + ").");
			return false;
		}
		SoulInfo info = BuildInfo(pawn, soulId);
		try
		{
			Scribe.saver.InitSaving(path, RootElement);
			Scribe_Deep.Look(ref info, "info");
			Pawn target = pawn;
			Scribe_Deep.Look(ref target, "pawn");
		}
		catch (Exception ex)
		{
			TLog.Error("Failed to save " + pawn + ": " + ex);
			return false;
		}
		finally
		{
			Scribe.saver.FinalizeSaving();
			Scribe.mode = LoadSaveMode.Inactive;
		}
		cache = null;
		return true;
	}

	private static SoulInfo BuildInfo(Pawn pawn, string soulId)
	{
		SoulInfo info = new SoulInfo
		{
			soulId = soulId,
			nameFull = pawn.Name?.ToStringFull,
			nameShort = pawn.Name?.ToStringShort ?? pawn.LabelShort,
			gender = pawn.gender.ToString(),
			birthAbsTicks = pawn.ageTracker.BirthAbsTicks,
			bioAgeTicks = pawn.ageTracker.AgeBiologicalTicks,
			xenotype = pawn.genes?.Xenotype?.defName,
			xenotypeLabel = pawn.genes?.XenotypeLabel,
			childhood = pawn.story?.Childhood?.defName,
			adulthood = pawn.story?.Adulthood?.defName,
			colonyName = (pawn.MapHeld?.Parent as Settlement)?.Name ?? Faction.OfPlayer?.Name,
			worldName = Verse.Find.World?.info?.name,
			exportedRealDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
			exportedGameDate = GenDate.DateFullStringAt(GenTicks.TicksAbs, Verse.Find.WorldGrid.LongLatOf(pawn.Tile)),
			gameVersion = VersionControl.CurrentVersionString,
			rjwSexperience = ModsConfig.IsActive("rim.job.world.sexperience") || ModsConfig.IsActive("Abraxas.RJW.Sexperience.Ideology")
		};
		if (pawn.story?.traits != null)
		{
			info.traits = pawn.story.traits.allTraits.Where((Trait t) => t.sourceGene == null).Select((Trait t) => t.def.defName + "|" + t.Degree).ToList();
		}
		if (pawn.skills != null)
		{
			info.skills = pawn.skills.skills.Select((SkillRecord s) => s.def.defName + "|" + s.Level + "|" + s.passion.ToString() + "|" + (s.TotallyDisabled ? "x" : "")).ToList();
		}
		if (pawn.relations != null)
		{
			foreach (DirectPawnRelation r in pawn.relations.DirectRelations)
			{
				if (r.otherPawn != null && Relations.IsPortable(r.def))
				{
					info.relations.Add(r.def.defName + "|" + TenseiWorld.SoulIdOf(r.otherPawn));
				}
			}
		}
		foreach (ModMetaData mod in ModsConfig.ActiveModsInLoadOrder)
		{
			info.modIds.Add(mod.PackageIdPlayerFacing.ToLowerInvariant());
			info.modNames.Add(mod.Name);
		}
		return info;
	}

	// ---------------------------------------------------------------- load

	// The pawn exactly as saved: still carrying the old world's ids and dangling references.
	// PawnPreparer turns it into a pawn that can live in this world.
	private static string TempLoadPath => Path.Combine(Path.GetTempPath(), "TenseiColonists_load.xml");

	public static Pawn LoadRaw(SoulInfo info, Action<XElement> edit = null)
	{
		if (info?.filePath == null || !File.Exists(info.filePath))
		{
			return null;
		}
		if (Scribe.mode != LoadSaveMode.Inactive)
		{
			TLog.Warn("Not loading " + info.soulId + ": the game is busy saving or loading (" + Scribe.mode + ").");
			return null;
		}
		string path;
		try
		{
			XElement pawnXml = ReadPawnElement(info);
			if (pawnXml == null)
			{
				return null;
			}
			edit?.Invoke(pawnXml);
			int cut = PawnXmlSanitizer.Sanitize(pawnXml, (string d) => DefDatabase<ThingDef>.GetNamedSilentFail(d) != null);
			TLog.Debug("Cut " + cut + " links to the old world from " + info.soulId);
			path = TempLoadPath;
			new XDocument(new XElement(RootElement, pawnXml)).Save(path);
		}
		catch (Exception ex)
		{
			TLog.Error("Failed to read " + info.filePath + ": " + ex);
			return null;
		}
		// Another mod may save its settings while our pawn is being built (a constructor patch),
		// which stops the loader half way. One more try usually works; give up after that.
		for (int attempt = 0; attempt < 2; attempt++)
		{
			Pawn pawn = TryLoad(path, out bool interrupted);
			if (!interrupted)
			{
				TryDelete(path);
				return pawn;
			}
			TLog.Warn("Loading " + info.soulId + " was interrupted by another save or load; " + (attempt == 0 ? "trying again." : "giving up."));
		}
		TryDelete(path);
		return null;
	}

	private static Pawn TryLoad(string path, out bool interrupted)
	{
		Pawn pawn = null;
		interrupted = false;
		try
		{
			Scribe.loader.InitLoading(path);
			Scribe.mode = LoadSaveMode.LoadingVars;
			Scribe_Deep.Look(ref pawn, "pawn");
			if (Scribe.mode != LoadSaveMode.LoadingVars)
			{
				interrupted = true;
				Scribe.loader.ForceStop();
				Scribe.mode = LoadSaveMode.Inactive;
				return null;
			}
			Scribe.loader.FinalizeLoading();
		}
		catch (Exception ex)
		{
			TLog.Error("Failed to load " + path + ": " + ex);
			try
			{
				Scribe.loader.ForceStop();
			}
			catch
			{
			}
			pawn = null;
		}
		finally
		{
			Scribe.mode = LoadSaveMode.Inactive;
		}
		return pawn;
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch
		{
		}
	}

	public static XElement ReadPawnElement(SoulInfo info)
	{
		try
		{
			return XDocument.Load(info.filePath).Root?.Element("pawn");
		}
		catch (Exception ex)
		{
			TLog.Warn("Could not read " + info.filePath + ": " + ex.Message);
			return null;
		}
	}

	public static void Delete(SoulInfo info)
	{
		try
		{
			if (info?.filePath != null && File.Exists(info.filePath))
			{
				File.Delete(info.filePath);
			}
		}
		catch (Exception ex)
		{
			TLog.Error("Could not delete " + info?.filePath + ": " + ex.Message);
		}
		TenseiMod.Settings.Overrides.Remove(info.soulId);
		TenseiMod.Settings.Protected.Remove(info.soulId);
		cache = null;
	}

	// ---------------------------------------------------------------- missing mods

	public static List<string> MissingMods(SoulInfo info)
	{
		List<string> missing = new List<string>();
		if (info.modIds.NullOrEmpty())
		{
			return missing;
		}
		HashSet<string> active = new HashSet<string>(ModsConfig.ActiveModsInLoadOrder.Select((ModMetaData m) => m.PackageIdPlayerFacing.ToLowerInvariant()));
		for (int i = 0; i < info.modIds.Count; i++)
		{
			if (!active.Contains(info.modIds[i]))
			{
				missing.Add(i < info.modNames.Count ? info.modNames[i] : info.modIds[i]);
			}
		}
		return missing;
	}

	// ---------------------------------------------------------------- VeteranColonist files

	public static List<string> LegacyFilesNotImported()
	{
		List<string> result = new List<string>();
		try
		{
			if (!Directory.Exists(LegacyFolder))
			{
				return result;
			}
			HashSet<string> done = new HashSet<string>(Souls.Where((SoulInfo s) => s.legacySource != null).Select((SoulInfo s) => s.legacySource));
			foreach (string path in Directory.GetFiles(LegacyFolder, "VeteranColonist_*.xml"))
			{
				if (!done.Contains(Path.GetFileName(path)))
				{
					result.Add(path);
				}
			}
		}
		catch (Exception ex)
		{
			TLog.Warn("Could not list VeteranColonist files: " + ex.Message);
		}
		return result;
	}

	// Copies each VeteranColonist file into this mod's format. The originals are left untouched.
	public static int ImportLegacy(out int failed)
	{
		failed = 0;
		int imported = 0;
		Directory.CreateDirectory(Folder);
		foreach (string path in LegacyFilesNotImported())
		{
			try
			{
				XDocument source = XDocument.Load(path);
				XElement pawnElement = source.Root?.Element("SavedColonist");
				if (pawnElement == null)
				{
					failed++;
					continue;
				}
				SoulInfo info = LegacyInfo.Build(pawnElement, Path.GetFileName(path), File.GetLastWriteTime(path));
				string target = PathFor(info.soulId);
				if (File.Exists(target))
				{
					// Another file carries the same pawn id (renamed and exported again, or a different world
					// that happened to use the same id). Keep both.
					info.soulId += "_" + Path.GetFileNameWithoutExtension(path).GetHashCode().ToString("x8");
					target = PathFor(info.soulId);
				}
				XElement pawnCopy = new XElement(pawnElement) { Name = "pawn" };
				XDocument doc = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement(RootElement, info.ToXml(), pawnCopy));
				doc.Save(target);
				imported++;
			}
			catch (Exception ex)
			{
				failed++;
				TLog.Warn("Could not import " + path + ": " + ex.Message);
			}
		}
		cache = null;
		return imported;
	}
}

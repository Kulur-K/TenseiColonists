using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using RimWorld;
using Verse;

namespace TenseiColonists;

// The summary written at the head of every saved colonist file. The list in the settings reads only
// this part, so it never has to load a whole pawn.
public class SoulInfo : IExposable
{
	public string soulId;
	public string legacySource;
	public string nameFull;
	public string nameShort;
	public string gender;
	public long birthAbsTicks;
	public long bioAgeTicks;
	public string xenotype;
	public string xenotypeLabel;
	public string childhood;
	public string adulthood;
	public List<string> traits = new List<string>();
	public List<string> skills = new List<string>();
	public List<string> relations = new List<string>();
	public string colonyName;
	public string worldName;
	public string exportedRealDate;
	public string exportedGameDate;
	public string gameVersion;
	public List<string> modIds = new List<string>();
	public List<string> modNames = new List<string>();
	public bool rjwSexperience;

	// Not saved: where the file lives.
	public string filePath;

	public void ExposeData()
	{
		Scribe_Values.Look(ref soulId, "soulId");
		Scribe_Values.Look(ref legacySource, "legacySource");
		Scribe_Values.Look(ref nameFull, "nameFull");
		Scribe_Values.Look(ref nameShort, "nameShort");
		Scribe_Values.Look(ref gender, "gender");
		Scribe_Values.Look(ref birthAbsTicks, "birthAbsTicks", 0L);
		Scribe_Values.Look(ref bioAgeTicks, "bioAgeTicks", 0L);
		Scribe_Values.Look(ref xenotype, "xenotype");
		Scribe_Values.Look(ref xenotypeLabel, "xenotypeLabel");
		Scribe_Values.Look(ref childhood, "childhood");
		Scribe_Values.Look(ref adulthood, "adulthood");
		Scribe_Collections.Look(ref traits, "traits", LookMode.Value);
		Scribe_Collections.Look(ref skills, "skills", LookMode.Value);
		Scribe_Collections.Look(ref relations, "relations", LookMode.Value);
		Scribe_Values.Look(ref colonyName, "colonyName");
		Scribe_Values.Look(ref worldName, "worldName");
		Scribe_Values.Look(ref exportedRealDate, "exportedRealDate");
		Scribe_Values.Look(ref exportedGameDate, "exportedGameDate");
		Scribe_Values.Look(ref gameVersion, "gameVersion");
		Scribe_Collections.Look(ref modIds, "modIds", LookMode.Value);
		Scribe_Collections.Look(ref modNames, "modNames", LookMode.Value);
		Scribe_Values.Look(ref rjwSexperience, "rjwSexperience", false);
	}

	public string DisplayName => nameShort.NullOrEmpty() ? (nameFull ?? soulId) : nameShort;

	public float BioAgeYears => bioAgeTicks / (float)GenDate.TicksPerYear;

	// Read the <info> element without going through Scribe.
	public static SoulInfo FromXml(XElement info)
	{
		SoulInfo s = new SoulInfo
		{
			soulId = Str(info, "soulId"),
			legacySource = Str(info, "legacySource"),
			nameFull = Str(info, "nameFull"),
			nameShort = Str(info, "nameShort"),
			gender = Str(info, "gender"),
			birthAbsTicks = Long(info, "birthAbsTicks"),
			bioAgeTicks = Long(info, "bioAgeTicks"),
			xenotype = Str(info, "xenotype"),
			xenotypeLabel = Str(info, "xenotypeLabel"),
			childhood = Str(info, "childhood"),
			adulthood = Str(info, "adulthood"),
			traits = List(info, "traits"),
			skills = List(info, "skills"),
			relations = List(info, "relations"),
			colonyName = Str(info, "colonyName"),
			worldName = Str(info, "worldName"),
			exportedRealDate = Str(info, "exportedRealDate"),
			exportedGameDate = Str(info, "exportedGameDate"),
			gameVersion = Str(info, "gameVersion"),
			modIds = List(info, "modIds"),
			modNames = List(info, "modNames"),
			rjwSexperience = string.Equals(Str(info, "rjwSexperience"), "True", StringComparison.OrdinalIgnoreCase)
		};
		return s;
	}

	// The same layout Scribe writes, for files built without Scribe (VeteranColonist imports).
	public XElement ToXml()
	{
		XElement e = new XElement("info");
		void Add(string name, object value)
		{
			if (value != null)
			{
				e.Add(new XElement(name, value is long l ? l.ToString(CultureInfo.InvariantCulture) : value.ToString()));
			}
		}
		void AddList(string name, List<string> values)
		{
			if (!values.NullOrEmpty())
			{
				e.Add(new XElement(name, values.Select((string v) => new XElement("li", v))));
			}
		}
		Add("soulId", soulId);
		Add("legacySource", legacySource);
		Add("nameFull", nameFull);
		Add("nameShort", nameShort);
		Add("gender", gender);
		Add("birthAbsTicks", birthAbsTicks);
		Add("bioAgeTicks", bioAgeTicks);
		Add("xenotype", xenotype);
		Add("xenotypeLabel", xenotypeLabel);
		Add("childhood", childhood);
		Add("adulthood", adulthood);
		AddList("traits", traits);
		AddList("skills", skills);
		AddList("relations", relations);
		Add("colonyName", colonyName);
		Add("worldName", worldName);
		Add("exportedRealDate", exportedRealDate);
		Add("exportedGameDate", exportedGameDate);
		Add("gameVersion", gameVersion);
		AddList("modIds", modIds);
		AddList("modNames", modNames);
		Add("rjwSexperience", rjwSexperience ? "True" : "False");
		return e;
	}

	private static string Str(XElement parent, string name) => parent.Element(name)?.Value;

	private static long Long(XElement parent, string name)
	{
		return long.TryParse(Str(parent, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0L;
	}

	private static List<string> List(XElement parent, string name)
	{
		XElement e = parent.Element(name);
		return e == null ? new List<string>() : e.Elements("li").Select((XElement li) => li.Value).ToList();
	}
}

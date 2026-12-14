using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace TenseiColonists;

// Builds the info block for a file written by the VeteranColonist mod, from the pawn XML alone.
internal static class LegacyInfo
{
	public static SoulInfo Build(XElement pawn, string fileName, DateTime written)
	{
		string id = pawn.Element("id")?.Value ?? fileName;
		XElement name = pawn.Element("name");
		string first = name?.Element("first")?.Value;
		string nick = name?.Element("nick")?.Value;
		string last = name?.Element("last")?.Value;
		XElement age = pawn.Element("ageTracker");
		XElement genes = pawn.Element("genes");
		XElement story = pawn.Element("story");
		SoulInfo info = new SoulInfo
		{
			soulId = SoulArchive.LegacyPrefix + id,
			legacySource = fileName,
			nameShort = nick ?? first ?? fileName,
			nameFull = string.Join(" ", new[] { first, nick != null && nick != first && nick != last ? "'" + nick + "'" : null, last }.Where((string s) => !string.IsNullOrEmpty(s))),
			gender = pawn.Element("gender")?.Value ?? "Male",
			birthAbsTicks = ParseLong(age?.Element("birthAbsTicks")?.Value),
			bioAgeTicks = ParseLong(age?.Element("ageBiologicalTicks")?.Value),
			xenotype = genes?.Element("xenotype")?.Value ?? "Baseliner",
			xenotypeLabel = genes?.Element("xenotypeName")?.Value,
			childhood = story?.Element("childhood")?.Value,
			adulthood = story?.Element("adulthood")?.Value,
			colonyName = null,
			worldName = null,
			exportedRealDate = written.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
			rjwSexperience = pawn.ToString().Contains("RJWSexperience")
		};
		XElement traits = story?.Element("traits")?.Element("allTraits");
		if (traits != null)
		{
			foreach (XElement li in traits.Elements("li"))
			{
				if (li.Element("sourceGene") != null && li.Element("sourceGene").Value != "null")
				{
					continue;
				}
				info.traits.Add(li.Element("def")?.Value + "|" + (li.Element("degree")?.Value ?? "0"));
			}
		}
		XElement skills = pawn.Element("skills")?.Element("skills");
		if (skills != null)
		{
			foreach (XElement li in skills.Elements("li"))
			{
				info.skills.Add(li.Element("def")?.Value + "|" + (li.Element("level")?.Value ?? "0") + "|" + (li.Element("passion")?.Value ?? "None") + "|");
			}
		}
		XElement relations = pawn.Descendants("directRelations").FirstOrDefault();
		if (relations != null)
		{
			foreach (XElement li in relations.Elements("li"))
			{
				string def = li.Element("def")?.Value;
				string other = li.Element("otherPawn")?.Value;
				if (def != null && other != null && other.StartsWith("Thing_") && Relations.IsPortable(def))
				{
					info.relations.Add(def + "|" + SoulArchive.LegacyPrefix + other.Substring("Thing_".Length));
				}
			}
		}
		return info;
	}

	private static long ParseLong(string s)
	{
		return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0L;
	}
}

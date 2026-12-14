using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace TenseiColonists;

// A saved pawn points at things of its old world (factions, ideoligions, other pawns, jobs).
// Those can't be found in another world, and loading them spams warnings and leaves null keys
// that break PostLoadInit of several trackers. They are cut out of the XML before loading.
internal static class PawnXmlSanitizer
{
	private static readonly Regex ExternalRef = new Regex(@"^(Thing|Faction|Ideo|Precept|Quest|Map|WorldObject|Lord|Battle|LogEntry|Tale|Bill|Site|Caravan|Settlement|TransportShip|Area|Zone|ApparelPolicy|FoodPolicy|DrugPolicy|ReadingPolicy|Outfit)_\S*\d+$");

	// A list entry that only exists to point at someone is dropped whole when that someone is gone.
	private static readonly HashSet<string> IdentityFields = new HashSet<string> { "otherPawn", "pawn", "faction" };

	// knownThingDef: whether a ThingDef of that name exists in this game (null: don't check).
	// Items of mods that are not loaded any more are dropped: a thing without a def breaks the whole load.
	public static int Sanitize(XElement pawn, Func<string, bool> knownThingDef = null)
	{
		int dropped = 0;
		if (knownThingDef != null)
		{
			List<XElement> things = pawn.Descendants("li").Where((XElement e) => e.Element("def") != null && e.Element("id") != null).ToList();
			foreach (XElement thing in things)
			{
				string def = thing.Element("def").Value.Trim();
				string stuff = thing.Element("stuff")?.Value.Trim();
				if (!knownThingDef(def) || (!stuff.NullOrEmptyOrNull() && !knownThingDef(stuff)))
				{
					if (thing.Ancestors().Contains(pawn))
					{
						thing.Remove();
						dropped++;
					}
				}
			}
		}
		XElement jobs = pawn.Element("jobs");
		if (jobs != null)
		{
			jobs.Element("curJob")?.Remove();
			jobs.Element("curDriver")?.Remove();
			jobs.Element("jobQueue")?.Remove();
		}
		HashSet<string> defined = new HashSet<string>(pawn.DescendantsAndSelf("id").Where((XElement e) => !e.HasElements).Select((XElement e) => "Thing_" + e.Value.Trim()));
		List<XElement> refs = pawn.Descendants().Where((XElement e) => !e.HasElements && IsExternal(e.Value.Trim(), defined)).ToList();
		int cut = 0;
		foreach (XElement leaf in refs)
		{
			if (!leaf.Ancestors().Contains(pawn))
			{
				continue; // went away with an entry removed earlier
			}
			cut++;
			if (leaf.Name.LocalName == "li")
			{
				RemoveEntry(leaf);
				continue;
			}
			XElement owner = leaf.Parent;
			if (owner != null && owner.Name.LocalName == "li" && IdentityFields.Contains(leaf.Name.LocalName))
			{
				RemoveEntry(owner);
				continue;
			}
			leaf.Value = "null";
		}
		return cut + dropped;
	}

	private static bool NullOrEmptyOrNull(this string text) => string.IsNullOrEmpty(text) || text == "null";

	private static bool IsExternal(string text, HashSet<string> defined)
	{
		return text.Length > 0 && text.Length < 80 && ExternalRef.IsMatch(text) && !defined.Contains(text);
	}

	// Removes a list entry; for a dictionary (<keys>/<values>) the matching entry of the other half goes too.
	private static void RemoveEntry(XElement li)
	{
		XElement list = li.Parent;
		XElement dict = list?.Parent;
		string half = list?.Name.LocalName;
		if (dict != null && (half == "keys" || half == "values"))
		{
			XElement keys = dict.Element("keys");
			XElement values = dict.Element("values");
			if (keys != null && values != null)
			{
				int index = list.Elements("li").ToList().IndexOf(li);
				List<XElement> k = keys.Elements("li").ToList();
				List<XElement> v = values.Elements("li").ToList();
				if (index >= 0 && index < k.Count && index < v.Count)
				{
					k[index].Remove();
					v[index].Remove();
					return;
				}
			}
		}
		li.Remove();
	}

	// Vanilla Skills Expanded keeps its expertise inside the skill tracker; regenerating skills leaves it alone,
	// so when skills are not inherited it is emptied here, before loading.
	public static void ClearExpertise(XElement pawn)
	{
		XElement expertise = pawn.Element("skills")?.Element("expertise");
		if (expertise != null)
		{
			expertise.ReplaceNodes(new XElement("expertise"));
		}
	}
}

using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace TenseiColonists;

internal static class XmlHead
{
	// Reads one child of the root element and stops, so listing many large pawn files stays fast.
	public static XElement ReadFirstChild(string path, string name)
	{
		using FileStream stream = File.OpenRead(path);
		using XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings { IgnoreComments = true, IgnoreWhitespace = true });
		if (!reader.ReadToFollowing(name))
		{
			return null;
		}
		return (XElement)XNode.ReadFrom(reader);
	}
}

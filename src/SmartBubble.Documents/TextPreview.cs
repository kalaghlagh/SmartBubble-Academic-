using System.IO.Compression;
using System.Text;
using System.Xml;

namespace SmartBubble.Documents;

public static class TextPreview
{
    // Plain text only. Never follow package relationships or resolve remote resources.
    public static string Read(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var entry = zip.GetEntry("word/document.xml") ?? throw new InvalidDataException();
        if (entry.Length > 8_000_000) throw new InvalidDataException();
        using var stream = entry.Open();
        using var xml = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 8_000_000
        });
        var result = new StringBuilder();
        while (result.Length < 32000 && xml.Read())
        {
            if (xml.NodeType == XmlNodeType.Text) result.Append(xml.Value.AsSpan(0, Math.Min(xml.Value.Length, 32000 - result.Length)));
            if (xml.NodeType == XmlNodeType.EndElement && xml.LocalName == "p") result.AppendLine();
        }
        return result.ToString();
    }
}

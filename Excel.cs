using System.IO.Compression;
using System.Security;
static class Excel
{
    public static string Quote(string s) => "\"" + (("=+-@".Contains(s.TrimStart().FirstOrDefault()) ? "'" : "") + s).Replace("\"", "\"\"") + "\"";
    public static void Write(string file, List<string[]> rows)
    {
        using var z = new ZipArchive(File.Create(file), ZipArchiveMode.Create);
        void Part(string name, string xml) { using var w = new StreamWriter(z.CreateEntry(name).Open()); w.Write(xml); }
        const string rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", ss = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        string Link(string type, string target) => $"<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='rId1' Type='{rel}/{type}' Target='{target}'/></Relationships>";
        Part("[Content_Types].xml", "<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Override PartName='/xl/workbook.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'/><Override PartName='/xl/worksheets/sheet1.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/></Types>");
        Part("_rels/.rels", Link("officeDocument", "xl/workbook.xml")); Part("xl/_rels/workbook.xml.rels", Link("worksheet", "worksheets/sheet1.xml"));
        Part("xl/workbook.xml", $"<workbook xmlns='{ss}' xmlns:r='{rel}'><sheets><sheet name='NEOS' sheetId='1' r:id='rId1'/></sheets></workbook>");
        using var sheet = new StreamWriter(z.CreateEntry("xl/worksheets/sheet1.xml").Open());
        sheet.Write($"<worksheet xmlns='{ss}'><cols><col min='1' max='{rows[0].Length}' width='23' customWidth='1'/></cols><sheetData>");
        foreach (var row in rows) { sheet.Write("<row>"); foreach (var s in row) sheet.Write("<c t='inlineStr'><is><t xml:space='preserve'>" + SecurityElement.Escape(s) + "</t></is></c>"); sheet.Write("</row>"); }
        sheet.Write("</sheetData></worksheet>");
    }
}

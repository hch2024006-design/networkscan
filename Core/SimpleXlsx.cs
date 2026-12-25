// SimpleXlsx - Ghi file Excel (.xlsx) toi gian, khong can thu vien ngoai (tu dong goi ZIP dang "stored").
// Mot sheet: dong tieu de dam + dong bang co dinh + bo loc, o van ban luon la chuoi (khong bi Excel tinh thanh cong thuc).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HachihiNetworkScanner.UI
{
    static class SimpleXlsx
    {
        // numericCols: chi so cot (0-based) ghi dang so
        public static void Write(string path, string sheetName, string[] headers, List<string[]> rows, double[] widths, int[] numericCols)
        {
            var numeric = new HashSet<int>(numericCols ?? new int[0]);
            var files = new List<KeyValuePair<string, byte[]>>();
            files.Add(Kv("[Content_Types].xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                "</Types>"));
            files.Add(Kv("_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                "</Relationships>"));
            files.Add(Kv("xl/workbook.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                "<sheets><sheet name=\"" + Esc(CleanSheetName(sheetName)) + "\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>"));
            files.Add(Kv("xl/_rels/workbook.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
                "</Relationships>"));
            files.Add(Kv("xl/styles.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
                "<font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font></fonts>" +
                "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF1E293B\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
                "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                "<cellXfs count=\"2\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyAlignment=\"1\"><alignment vertical=\"center\"/></xf></cellXfs>" +
                "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>"));

            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            sb.Append("<sheetFormatPr defaultRowHeight=\"15\"/>");
            if (widths != null && widths.Length > 0)
            {
                sb.Append("<cols>");
                for (int i = 0; i < widths.Length; i++)
                    sb.Append("<col min=\"" + (i + 1) + "\" max=\"" + (i + 1) + "\" width=\"" + widths[i].ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "\" customWidth=\"1\"/>");
                sb.Append("</cols>");
            }
            sb.Append("<sheetData>");
            sb.Append("<row r=\"1\" ht=\"22\" customHeight=\"1\">");
            for (int c = 0; c < headers.Length; c++) AppendText(sb, Ref(c, 1), headers[c], 1);
            sb.Append("</row>");
            for (int r = 0; r < rows.Count; r++)
            {
                int rowNo = r + 2;
                sb.Append("<row r=\"" + rowNo + "\">");
                string[] row = rows[r];
                for (int c = 0; c < row.Length; c++)
                {
                    double d;
                    if (numeric.Contains(c) && double.TryParse(row[c], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d))
                        sb.Append("<c r=\"" + Ref(c, rowNo) + "\"><v>" + d.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "</v></c>");
                    else AppendText(sb, Ref(c, rowNo), row[c], 0);
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData>");
            if (headers.Length > 0)
                sb.Append("<autoFilter ref=\"A1:" + Ref(headers.Length - 1, Math.Max(1, rows.Count + 1)) + "\"/>");
            sb.Append("</worksheet>");
            files.Add(Kv("xl/worksheets/sheet1.xml", sb.ToString()));

            WriteZip(path, files);
        }

        static KeyValuePair<string, byte[]> Kv(string name, string xml)
        {
            return new KeyValuePair<string, byte[]>(name, new UTF8Encoding(false).GetBytes(xml));
        }

        static void AppendText(StringBuilder sb, string r, string text, int style)
        {
            sb.Append("<c r=\"" + r + "\" t=\"inlineStr\"" + (style != 0 ? " s=\"" + style + "\"" : "") + "><is><t xml:space=\"preserve\">")
              .Append(Esc(text ?? "")).Append("</t></is></c>");
        }

        static string Ref(int col, int row)
        {
            string c = "";
            int n = col + 1;
            while (n > 0) { int m = (n - 1) % 26; c = (char)('A' + m) + c; n = (n - 1) / 26; }
            return c + row;
        }

        static string CleanSheetName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "Sheet1";
            foreach (char ch in new[] { ':', '\\', '/', '?', '*', '[', ']' }) s = s.Replace(ch, ' ');
            s = s.Trim();
            if (s.Length == 0) s = "Sheet1";
            return s.Length > 31 ? s.Substring(0, 31) : s;
        }

        // loai ky tu dieu khien khong hop le trong XML 1.0 va ma hoa cac ky tu dac biet
        static string Esc(string s)
        {
            var sb = new StringBuilder(s.Length + 8);
            foreach (char ch in s)
            {
                if (ch == '&') sb.Append("&amp;");
                else if (ch == '<') sb.Append("&lt;");
                else if (ch == '>') sb.Append("&gt;");
                else if (ch == '"') sb.Append("&quot;");
                else if (ch < 0x20 && ch != '\t' && ch != '\n' && ch != '\r') continue;
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        // ---------- ZIP "stored" (khong nen) ----------
        static uint[] crcTable;
        static uint Crc32(byte[] data)
        {
            if (crcTable == null)
            {
                crcTable = new uint[256];
                for (uint i = 0; i < 256; i++)
                {
                    uint c = i;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                    crcTable[i] = c;
                }
            }
            uint crc = 0xFFFFFFFFu;
            foreach (byte b in data) crc = crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }

        static void WriteZip(string path, List<KeyValuePair<string, byte[]>> files)
        {
            DateTime now = DateTime.Now;
            ushort dosTime = (ushort)((now.Hour << 11) | (now.Minute << 5) | (now.Second / 2));
            ushort dosDate = (ushort)(((now.Year - 1980) << 9) | (now.Month << 5) | now.Day);
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var w = new BinaryWriter(fs))
            {
                var offsets = new List<long>();
                var crcs = new List<uint>();
                foreach (var f in files)
                {
                    offsets.Add(fs.Position);
                    uint crc = Crc32(f.Value);
                    crcs.Add(crc);
                    byte[] name = Encoding.UTF8.GetBytes(f.Key);
                    w.Write(0x04034b50u); w.Write((ushort)20); w.Write((ushort)0x0800); w.Write((ushort)0);
                    w.Write(dosTime); w.Write(dosDate); w.Write(crc);
                    w.Write((uint)f.Value.Length); w.Write((uint)f.Value.Length);
                    w.Write((ushort)name.Length); w.Write((ushort)0);
                    w.Write(name); w.Write(f.Value);
                }
                long cdStart = fs.Position;
                for (int i = 0; i < files.Count; i++)
                {
                    byte[] name = Encoding.UTF8.GetBytes(files[i].Key);
                    w.Write(0x02014b50u); w.Write((ushort)20); w.Write((ushort)20); w.Write((ushort)0x0800); w.Write((ushort)0);
                    w.Write(dosTime); w.Write(dosDate); w.Write(crcs[i]);
                    w.Write((uint)files[i].Value.Length); w.Write((uint)files[i].Value.Length);
                    w.Write((ushort)name.Length); w.Write((ushort)0); w.Write((ushort)0);
                    w.Write((ushort)0); w.Write((ushort)0); w.Write(0u);
                    w.Write((uint)offsets[i]);
                    w.Write(name);
                }
                long cdSize = fs.Position - cdStart;
                w.Write(0x06054b50u); w.Write((ushort)0); w.Write((ushort)0);
                w.Write((ushort)files.Count); w.Write((ushort)files.Count);
                w.Write((uint)cdSize); w.Write((uint)cdStart); w.Write((ushort)0);
            }
        }
    }
}

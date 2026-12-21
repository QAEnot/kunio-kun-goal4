using System;
using System.Collections.Generic;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Boot;

/// <summary>Original 5×7 capitals for the title and diagnostics when no pack supplies letters.</summary>
internal static class BootFont
{
    private static readonly Lazy<PixelFont> Fallback = new(Create);

    internal static PixelFont For(PixelFont font) => font.Covers("A") && font.Covers("Я") ? font : Fallback.Value;

    private static PixelFont Create()
    {
        var glyphs = new Dictionary<string, byte[]>();
        void Add(string chars, params byte[] rows)
        {
            var glyph = new byte[8];
            for (int i = 0; i < rows.Length; i++) glyph[i] = (byte)(rows[i] << 2);
            foreach (char c in chars)
            {
                glyphs[c.ToString()] = glyph;
                glyphs[char.ToLowerInvariant(c).ToString()] = glyph;
            }
        }

        Add("AА", 14,17,17,31,17,17,17);
        Add("BВ", 30,17,17,30,17,17,30);
        Add("CС", 14,17,16,16,16,17,14);
        Add("D", 30,17,17,17,17,17,30);
        Add("EЕ", 31,16,16,30,16,16,31);
        Add("F", 31,16,16,30,16,16,16);
        Add("G", 14,17,16,23,17,17,15);
        Add("HН", 17,17,17,31,17,17,17);
        Add("I", 14,4,4,4,4,4,14);
        Add("J", 7,2,2,2,2,18,12);
        Add("KК", 17,18,20,24,20,18,17);
        Add("L", 16,16,16,16,16,16,31);
        Add("MМ", 17,27,21,21,17,17,17);
        Add("N", 17,25,25,21,19,19,17);
        Add("OО", 14,17,17,17,17,17,14);
        Add("PР", 30,17,17,30,16,16,16);
        Add("R", 30,17,17,30,20,18,17);
        Add("S", 15,16,16,14,1,1,30);
        Add("TТ", 31,4,4,4,4,4,4);
        Add("U", 17,17,17,17,17,17,14);
        Add("W", 17,17,17,21,21,27,17);
        Add("XХ", 17,17,10,4,10,17,17);
        Add("Б", 31,16,16,30,17,17,30);
        Add("Г", 31,16,16,16,16,16,16);
        Add("Д", 6,10,10,10,10,31,17);
        Add("Ё", 10,0,31,16,30,16,31);
        Add("Ж", 21,21,21,14,21,21,21);
        Add("З", 30,1,1,14,1,1,30);
        Add("И", 17,17,19,21,25,17,17);
        Add("Й", 10,4,17,19,21,25,17);
        Add("Л", 7,9,9,9,9,9,17);
        Add("П", 31,17,17,17,17,17,17);
        Add("У", 17,17,17,15,1,1,30);
        Add("Ф", 4,14,21,21,21,14,4);
        Add("Ц", 18,18,18,18,18,31,1);
        Add("Ч", 17,17,17,15,1,1,1);
        Add("Ш", 21,21,21,21,21,21,31);
        Add("Щ", 21,21,21,21,21,31,1);
        Add("Ъ", 24,8,8,14,9,9,14);
        Add("Ы", 17,17,17,29,21,21,29);
        Add("Ь", 16,16,16,30,17,17,30);
        Add("Э", 14,17,1,7,1,17,14);
        Add("Ю", 18,21,21,29,21,21,18);
        Add("Я", 15,17,17,15,5,9,17);
        Add("0", 14,17,19,21,25,17,14);
        Add("1", 4,12,4,4,4,4,14);
        Add("2", 14,17,1,2,4,8,31);
        Add("3", 30,1,1,14,1,1,30);
        Add("4", 2,6,10,18,31,2,2);
        Add("5", 31,16,16,30,1,1,30);
        Add("6", 14,16,16,30,17,17,14);
        Add("7", 31,1,2,4,8,8,8);
        Add("8", 14,17,17,14,17,17,14);
        Add("9", 14,17,17,15,1,1,14);
        Add(".", 0,0,0,0,0,0,4);
        Add(",", 0,0,0,0,0,4,8);
        Add(":", 0,0,4,0,0,4,0);
        Add("-—", 0,0,0,31,0,0,0);
        Add("(", 2,4,8,8,8,4,2);
        Add(")", 8,4,2,2,2,4,8);
        return PixelFont.Create([glyphs]);
    }
}

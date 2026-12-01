using System.Collections.Generic;

namespace LegitEnough.Sim
{
    /// <summary>A (non-game) country whose real passport a visa customer brings. Covers and formats are invented.</summary>
    public sealed class Nationality
    {
        public string Country = "";
        public string Adjective = "";
        /// <summary>Two-letter code, the passport number prefix.</summary>
        public string Code = "";
        public CoverColor Cover;
        public DateFormat Format;

        public Nationality(string country, string adjective, string code, CoverColor cover, DateFormat format)
        {
            Country = country;
            Adjective = adjective;
            Code = code;
            Cover = cover;
            Format = format;
        }
    }

    /// <summary>
    /// Birth city to nationality for visa customers' own passports. Game-country birth cities draw from
    /// the pool instead (born there, citizen elsewhere), so an own passport never shares a nationality
    /// with a template: the template trap stays "where you're going". Nationality never picks dialogue.
    /// </summary>
    public static class Nationalities
    {
        static readonly Nationality Algeria = new Nationality("ALGERIA", "ALGERIAN", "DZ", CoverColor.Green, DateFormat.DmySlashes);
        static readonly Nationality Tunisia = new Nationality("TUNISIA", "TUNISIAN", "TN", CoverColor.DarkRed, DateFormat.DmySlashes);
        static readonly Nationality Senegal = new Nationality("SENEGAL", "SENEGALESE", "SN", CoverColor.Green, DateFormat.DmySlashes);
        static readonly Nationality Poland = new Nationality("POLAND", "POLISH", "PL", CoverColor.DarkRed, DateFormat.DmyDots);
        static readonly Nationality Nigeria = new Nationality("NIGERIA", "NIGERIAN", "NG", CoverColor.Green, DateFormat.DMonY);
        static readonly Nationality Ghana = new Nationality("GHANA", "GHANAIAN", "GH", CoverColor.Black, DateFormat.DMonY);
        static readonly Nationality Egypt = new Nationality("EGYPT", "EGYPTIAN", "EG", CoverColor.Green, DateFormat.DmySlashes);
        static readonly Nationality Lebanon = new Nationality("LEBANON", "LEBANESE", "LB", CoverColor.Navy, DateFormat.DmySlashes);
        static readonly Nationality Afghanistan = new Nationality("AFGHANISTAN", "AFGHAN", "AF", CoverColor.Black, DateFormat.YmdDashes);
        static readonly Nationality Pakistan = new Nationality("PAKISTAN", "PAKISTANI", "PK", CoverColor.Green, DateFormat.DMonY);
        static readonly Nationality India = new Nationality("INDIA", "INDIAN", "IN", CoverColor.Navy, DateFormat.DmySlashes);
        static readonly Nationality Bangladesh = new Nationality("BANGLADESH", "BANGLADESHI", "BD", CoverColor.Green, DateFormat.DMonY);
        static readonly Nationality Philippines = new Nationality("PHILIPPINES", "FILIPINO", "PH", CoverColor.Navy, DateFormat.DMonY);
        static readonly Nationality Brazil = new Nationality("BRAZIL", "BRAZILIAN", "BR", CoverColor.Navy, DateFormat.DmySlashes);
        static readonly Nationality Colombia = new Nationality("COLOMBIA", "COLOMBIAN", "CO", CoverColor.DarkRed, DateFormat.DmySlashes);
        static readonly Nationality Peru = new Nationality("PERU", "PERUVIAN", "PE", CoverColor.DarkRed, DateFormat.DmySlashes);
        static readonly Nationality Ukraine = new Nationality("UKRAINE", "UKRAINIAN", "UA", CoverColor.Navy, DateFormat.DmyDots);
        static readonly Nationality Georgia = new Nationality("GEORGIA", "GEORGIAN", "GE", CoverColor.DarkRed, DateFormat.DmyDots);
        static readonly Nationality Armenia = new Nationality("ARMENIA", "ARMENIAN", "AM", CoverColor.Navy, DateFormat.DmyDots);
        static readonly Nationality Azerbaijan = new Nationality("AZERBAIJAN", "AZERBAIJANI", "AZ", CoverColor.Green, DateFormat.DmyDots);
        static readonly Nationality Romania = new Nationality("ROMANIA", "ROMANIAN", "RO", CoverColor.DarkRed, DateFormat.DmyDots);
        static readonly Nationality Bulgaria = new Nationality("BULGARIA", "BULGARIAN", "BG", CoverColor.DarkRed, DateFormat.DmyDots);
        static readonly Nationality Albania = new Nationality("ALBANIA", "ALBANIAN", "AL", CoverColor.DarkRed, DateFormat.DmyDots);
        static readonly Nationality Morocco = new Nationality("MOROCCO", "MOROCCAN", "MA", CoverColor.Green, DateFormat.DmySlashes);
        static readonly Nationality Jordan = new Nationality("JORDAN", "JORDANIAN", "JO", CoverColor.Black, DateFormat.DmySlashes);
        static readonly Nationality Belarus = new Nationality("BELARUS", "BELARUSIAN", "BY", CoverColor.DarkRed, DateFormat.DmyDots);
        static readonly Nationality Serbia = new Nationality("SERBIA", "SERBIAN", "RS", CoverColor.DarkRed, DateFormat.DmyDots);
        static readonly Nationality Bosnia = new Nationality("BOSNIA AND HERZEGOVINA", "BOSNIAN", "BA", CoverColor.Navy, DateFormat.DmyDots);
        static readonly Nationality Portugal = new Nationality("PORTUGAL", "PORTUGUESE", "PT", CoverColor.DarkRed, DateFormat.DmySlashes);
        static readonly Nationality Spain = new Nationality("SPAIN", "SPANISH", "ES", CoverColor.DarkRed, DateFormat.DmySlashes);
        static readonly Nationality Netherlands = new Nationality("NETHERLANDS", "DUTCH", "NL", CoverColor.DarkRed, DateFormat.DmyDots);
        static readonly Nationality Belgium = new Nationality("BELGIUM", "BELGIAN", "BE", CoverColor.DarkRed, DateFormat.DmyDots);

        /// <summary>Every nationality, in table order (the fallback pool for game-country birth cities).</summary>
        public static readonly Nationality[] All =
        {
            Algeria, Tunisia, Senegal, Poland, Nigeria, Ghana, Egypt, Lebanon, Afghanistan, Pakistan, India, Bangladesh,
            Philippines, Brazil, Colombia, Peru, Ukraine, Georgia, Armenia, Azerbaijan, Romania, Bulgaria, Albania, Morocco,
            Jordan, Belarus, Serbia, Bosnia, Portugal, Spain, Netherlands, Belgium,
        };

        static readonly Dictionary<string, Nationality> ByCity = new Dictionary<string, Nationality>
        {
            ["ALGIERS"] = Algeria, ["TUNIS"] = Tunisia, ["DAKAR"] = Senegal, ["KRAKOW"] = Poland, ["GDANSK"] = Poland,
            ["LAGOS"] = Nigeria, ["ACCRA"] = Ghana, ["CAIRO"] = Egypt, ["BEIRUT"] = Lebanon, ["KABUL"] = Afghanistan,
            ["KARACHI"] = Pakistan, ["MUMBAI"] = India, ["DHAKA"] = Bangladesh, ["MANILA"] = Philippines,
            ["SAO PAULO"] = Brazil, ["BOGOTA"] = Colombia, ["LIMA"] = Peru, ["KYIV"] = Ukraine, ["ODESSA"] = Ukraine,
            ["TBILISI"] = Georgia, ["YEREVAN"] = Armenia, ["BAKU"] = Azerbaijan, ["BUCHAREST"] = Romania, ["SOFIA"] = Bulgaria,
            ["TIRANA"] = Albania, ["CASABLANCA"] = Morocco, ["AMMAN"] = Jordan, ["MINSK"] = Belarus, ["BELGRADE"] = Serbia,
            ["SARAJEVO"] = Bosnia, ["PORTO"] = Portugal, ["VALENCIA"] = Spain, ["ROTTERDAM"] = Netherlands, ["LIEGE"] = Belgium,
        };

        /// <summary>The nationality on an own passport. Draws from the visa stream only when the city is a game country's.</summary>
        public static Nationality For(string birthCity, Rng visaRng)
        {
            if (birthCity != null && ByCity.TryGetValue(Labels.Normalize(birthCity), out var n)) return n;
            return visaRng.Pick(All);
        }

        /// <summary>A nationality by adjective or country name (null if unknown).</summary>
        public static Nationality Find(string text)
        {
            string k = Labels.Normalize(text);
            foreach (var n in All) if (n.Adjective == k || n.Country == k) return n;
            return null;
        }
    }
}

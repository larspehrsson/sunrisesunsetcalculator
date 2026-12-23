using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;


// https://icalendar.org/validator.html?url=https://sunrise.azurewebsites.net/SunsetSunrise/GetSunData/-37,815018/144,946014/Torquay
// https://sunrise.azurewebsites.net/SunsetSunrise/GetSunData/-37,815018/144,946014/Torquay
// https://localhost:44326/SunsetSunrise/GetSunData/-37,815018/144,946014/Torquay

namespace SunsetSunriseCore
{
    public static class Sun
    {
        public static string data(double latitude, double longitude, string location)
        {
            return data(latitude, longitude, location, DateTime.Now);
        }

        public static string data(double latitude, double longitude, string location, DateTime now)
        {
            List<SunsetSunriseDetails> sunriseDetailList = SunriseCalculator.Udtræk(latitude, longitude, location, now);
            var sb = new StringBuilder(32768);
            vcalstart(sb);
            vcalcontent(sb, sunriseDetailList);
            vcalend(sb);
            return sb.ToString();
        }

        public static List<SunsetSunriseDetails> dataList(double latitude, double longitude, string location)
        {
            var sunriseDetailList = SunriseCalculator.Udtræk(latitude, longitude, location);
            return sunriseDetailList;
        }

        private static void sboutappend(StringBuilder sb, string what)
        {
            if (what == null)
                return;

            // Defense-in-depth: strip raw CR/LF so values can never inject new iCalendar lines.
            what = what.Replace("\r", string.Empty).Replace("\n", string.Empty);

            if (what.Length == 0)
            {
                sb.Append("\r\n");
                return;
            }

            int index = 0;
            bool firstSegment = true;

            while (index < what.Length)
            {
                // RFC 5545 §3.1 limits lines to 75 UTF-8 octets (excluding CRLF).
                int maxBytes = firstSegment ? 73 : 72;
                int byteCount = 0;
                int charCount = 0;

                while (index + charCount < what.Length)
                {
                    int runeChars = char.IsHighSurrogate(what[index + charCount]) &&
                                    index + charCount + 1 < what.Length &&
                                    char.IsLowSurrogate(what[index + charCount + 1])
                        ? 2
                        : 1;

                    int runeBytes = Encoding.UTF8.GetByteCount(what.AsSpan(index + charCount, runeChars));
                    if (byteCount + runeBytes > maxBytes && charCount > 0)
                        break;

                    byteCount += runeBytes;
                    charCount += runeChars;
                }

                if (!firstSegment)
                {
                    sb.Append(' ');
                }

                sb.Append(what, index, charCount);
                sb.Append("\r\n");

                index += charCount;
                firstSegment = false;
            }
        }

        private static string EscapeIcsText(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            var sb = new StringBuilder(value.Length + 8);
            foreach (char ch in value)
            {
                if (ch == '\r' || ch == '\n' || char.IsControl(ch))
                    continue;

                switch (ch)
                {
                    case '\\':
                        sb.Append(@"\\");
                        break;
                    case ';':
                        sb.Append(@"\;");
                        break;
                    case ',':
                        sb.Append(@"\,");
                        break;
                    default:
                        sb.Append(ch);
                        break;
                }
            }

            return sb.ToString();
        }

        private static string SanitizeUidToken(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "location";

            var sb = new StringBuilder(value.Length);
            foreach (char ch in value)
            {
                if (char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.')
                {
                    sb.Append(ch);
                }
                else if (ch == ' ')
                {
                    sb.Append('-');
                }
            }

            return sb.Length > 0 ? sb.ToString() : "location";
        }

        private static void vcalstart(StringBuilder sb)
        {
            sboutappend(sb, "BEGIN:VCALENDAR");
            sboutappend(sb, "VERSION:2.0");
            sboutappend(sb, "PRODID:-//pehrsson.info");
            sboutappend(sb, "CALSCALE:GREGORIAN");
            sboutappend(sb, "METHOD:PUBLISH");
            sboutappend(sb, "X-MS-OLK-FORCEINSPECTOROPEN:FALSE");
            sboutappend(sb, "X-WR-CALNAME:SunriseSunset");
            sboutappend(sb, $"X-WR-RELCALID;VALUE=TEXT:{Guid.NewGuid()}@pehrsson.info");
            sboutappend(sb, "X-WR-CALDESC;VALUE=TEXT:Sunrise and sunset for any point on earth.");
            sboutappend(sb, "X-PUBLISHED-TTL;VALUE=TEXT:P1W");
            sboutappend(sb, "REFRESH-INTERVAL;VALUE=DURATION:P1D");
            sboutappend(sb, "X-OWNER;VALUE=TEXT:CN=\"Lars Pehrsson\":mailto:info@pehrsson.info");
            sboutappend(sb, "X-APPLE-CALENDAR-COLOR:#FFD966");
            sboutappend(sb, "X-OUTLOOK-COLOR:#FFD966");
            sboutappend(sb, "X-FUNAMBOL-COLOR:#FFD966");
            sboutappend(sb, "X-LOTUS-CHARSET:UTF-8");
        }

        private static void vcalcontent(StringBuilder sb, List<SunsetSunriseDetails> sunriseDetailList)
        {
            string utcStamp = $"{DateTime.UtcNow:yyyyMMddTHHmmssZ}";

            foreach (var detail in sunriseDetailList)
            {
                string safeUidLocation = SanitizeUidToken(detail.Location);
                string escapedLocation = EscapeIcsText(detail.Location);

                sboutappend(sb, "BEGIN:VEVENT");
                sboutappend(sb, $"UID:sunset-{detail.Date:yyyyMMdd}-{safeUidLocation}@pehrsson.info");
                sboutappend(sb, $"DTSTART;VALUE=DATE:{detail.Date:yyyyMMdd}");
                sboutappend(sb, $"DTEND;VALUE=DATE:{detail.Date.AddDays(1):yyyyMMdd}");
                sboutappend(sb, "X-FUNAMBOL-ALLDAY:1");
                sboutappend(sb, "X-MICROSOFT-CDO-ALLDAYEVENT:TRUE");
                sboutappend(sb, "CLASS:PUBLIC");
                sboutappend(sb, "TRANSP:TRANSPARENT");
                sboutappend(sb, $"SUMMARY;LANGUAGE=en:{detail.Summary}");

                var sunEvents = GetSunEvents(detail);
                var moonEvents = GetMoonEvents(detail);
                string daylength = $"{(int)detail.Daylength.TotalHours} h {detail.Daylength.Minutes} min {detail.Daylength.Seconds} s";
                string change = $"{(int)detail.Change.TotalMinutes} min {detail.Change.Seconds} s";

                sboutappend(sb, "DESCRIPTION;LANGUAGE=en:" +
                            string.Concat(sunEvents.Select(e => $" {e.Text} {e.Name}\\n")) +
                            " \\n" +
                            $" {daylength}  Daylength" + "\\n" +
                            $" {change}  Change" + "\\n" +
                            " \\n" +
                            string.Concat(moonEvents.Select(e => e.Text == null ? $" {e.Name}\\n" : $" {e.Text} {e.Name}\\n")) +
                            $" {detail.MoonDistance} Moon distance" + "\\n" +
                            $" {detail.Moonphase}");

                sboutappend(sb, $"X-ALT-DESC;FMTTYPE=text/html:<!DOCTYPE HTML PUBLIC \"-//W3C//DTD HTML 3.2//EN\">");
                sboutappend(sb, $" <HEAD>");
                sboutappend(sb, $" <META NAME=\"Generator\" CONTENT=\"MS Exchange Server version rmj.rmm.rup.rpr\">");
                sboutappend(sb, $" <TITLE>{detail.Summary}</TITLE>");
                sboutappend(sb, $" </HEAD>");
                sboutappend(sb, $" <BODY>");
                sboutappend(sb, $" <HTML>");
                foreach (var e in sunEvents)
                    sboutappend(sb, $" {e.Name + ":",-19} {e.Text}<br />");
                sboutappend(sb, $" Daylength:          {daylength}<br />");
                sboutappend(sb, $" Change:             {change}<br />");
                foreach (var e in moonEvents)
                    sboutappend(sb, e.Text == null ? $" {e.Name}<br />" : $" {e.Name + ":",-19} {e.Text}<br />");
                sboutappend(sb, $" Moon distance:      {detail.MoonDistance} km <br />");
                sboutappend(sb, $" Moonphase:          {detail.Moonphase}<br />");
                sboutappend(sb, $" Timezone:           {System.Net.WebUtility.HtmlEncode(detail.DaylightSavingName)}<br />");
                sboutappend(sb, " </HTML>");
                sboutappend(sb, " </BODY>");

                sboutappend(sb, FormattableString.Invariant($"GEO:{detail.Latitude};{detail.Longitude}"));
                sboutappend(sb, $"LOCATION:{escapedLocation}");

                sboutappend(sb, "CONTACT:Lars Pehrsson, info@pehrsson.info");
                sboutappend(sb, "TRANSP:TRANSPARENT");
                sboutappend(sb, "X-MICROSOFT-CDO-BUSYSTATUS:FREE");
                sboutappend(sb, "STATUS:CONFIRMED");
                sboutappend(sb, "PRIORITY:5");
                sboutappend(sb, "SEQUENCE:3400");
                sboutappend(sb, $"CREATED;VALUE=DATE-TIME:{utcStamp}");
                sboutappend(sb, $"LAST-MODIFIED;VALUE=DATE-TIME:{utcStamp}");
                sboutappend(sb, $"DTSTAMP;VALUE=DATE-TIME:{utcStamp}");
                sboutappend(sb, "END:VEVENT");
            }
        }

        // Only the events that happen: in summer it may never get fully dark, and near the poles the sun may stay up or down.
        private static List<(string Name, string Text)> GetSunEvents(SunsetSunriseDetails detail)
        {
            var events = new (string Name, DateTime? Time)[]
            {
                ("Astronomical dawn", detail.AstronomicalDawn),
                ("Nautical dawn", detail.NauticalDawn),
                ("Civil dawn", detail.CivilDawn),
                ("SunRise", detail.SunRise),
                ("Noon", detail.Noon),
                ("SunSet", detail.SunSet),
                ("Civil dusk", detail.CivilDusk),
                ("Nautical dusk", detail.NauticalDusk),
                ("Astronomical dusk", detail.AstronomicalDusk)
            };

            return events.Where(e => e.Time.HasValue).Select(e => (e.Name, $"{e.Time:HH:mm}")).ToList();
        }

        // In time order. The moon rises about 50 minutes later each day, so some days have no moonrise or no moonset.
        private static List<(string Name, string Text)> GetMoonEvents(SunsetSunriseDetails detail)
        {
            var events = new (string Name, string Missing, DateTime? Time)[]
            {
                ("MoonRise", "No moonrise today", detail.MoonRise),
                ("MoonSet", "No moonset today", detail.MoonSet)
            };

            return events
                .OrderBy(e => e.Time ?? DateTime.MaxValue)
                .Select(e => e.Time.HasValue ? (e.Name, $"{e.Time:yyyy-MM-dd HH:mm}") : (e.Missing, null))
                .ToList();
        }

        private static void vcalend(StringBuilder sb)
        {
            sboutappend(sb, "END:VCALENDAR");
        }
    }
}
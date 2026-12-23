using System;
using System.Collections.Generic;
using CoordinateSharp;
using GeoTimeZone;
using Innovative.SolarCalculator;
using TimeZoneConverter;

//  http://www.timeanddate.com/sun/usa/seattle
//  http://www.esrl.noaa.gov/gmd/grad/solcalc/
//  Torquay, Australia
//            var latitude = -37.815018;
//            var longitude = 144.946014;
//            TimeZoneInfo local = TimeZoneInfo.Local;

namespace SunsetSunriseCore
{
    public static class SunriseCalculator
    {
        // The calendar runs from 6 days before today to 60 days after.
        private const int FirstDay = -6;
        private const int LastDay = 60;

        public static List<SunsetSunriseDetails> Udtræk(double latitude, double longitude, string location)
        {
            return Udtræk(latitude, longitude, location, DateTime.Now);
        }

        public static List<SunsetSunriseDetails> Udtræk(double latitude, double longitude, string location, DateTime now)
        {
            List<SunsetSunriseDetails> sunriseDetailList = new List<SunsetSunriseDetails>();

            var tzIana = TimeZoneLookup.GetTimeZone(latitude, longitude).Result;

            if (!TZConvert.TryGetTimeZoneInfo(tzIana, out var localTimeZone))
            {
                localTimeZone = TimeZoneInfo.Utc;
            }

            var olddaylength = new LocalDay(latitude, longitude, now.AddDays(FirstDay - 1), localTimeZone).DayLength;

            for (int i = FirstDay; i <= LastDay; i++)
            {
                DateTime currentDate = now.AddDays(i);
                var day = new LocalDay(latitude, longitude, currentDate, localTimeZone);
                var celestial = day.Celestial;
                var daylightsaving = localTimeZone.IsDaylightSavingTime(day.Noon);

                var sunrise = day.SunRise;
                var sunset = day.SunSet;
                var dayLength = day.DayLength;
                var dayDiff = dayLength - olddaylength;

                var moon = celestial.MoonIllum.PhaseName switch
                {
                    "New Moon" => "🌑",
                    "First Quarter" => "🌓",
                    "Full Moon" => "🌕",
                    "Last Quarter" => "🌗",
                    _ => ""
                };

                var sun = (sunrise, sunset) switch
                {
                    (null, null) => dayLength > TimeSpan.Zero ? "Sun up all day" : "Sun down all day",
                    (null, _) => $"↓ {sunset:HH:mm}",
                    (_, null) => $"↑ {sunrise:HH:mm}",
                    _ => $"↑ {sunrise:HH:mm}, ↓ {sunset:HH:mm}"
                };

                var summary = $"☀️ {sun} {moon}";

                moon = celestial.MoonIllum.PhaseName switch
                {
                    "Waxing Crescent" => "🌒",
                    "Waxing Gibbous" => "🌔",
                    "Waning Crescent" => "🌘",
                    "New Moon" => "🌑",
                    "First Quarter" => "🌓",
                    "Full Moon" => "🌕",
                    "Last Quarter" => "🌗",
                    _ => ""
                };

                var sunsetDetails = new SunsetSunriseDetails
                {
                    Date = currentDate,
                    DaylightSaving = daylightsaving,
                    DaylightSavingName = daylightsaving ? localTimeZone.DaylightName : localTimeZone.StandardName,
                    Summary = summary,
                    AstronomicalDawn = day.At(x => x.AdditionalSolarTimes.AstronomicalDawn),
                    AstronomicalDusk = day.At(x => x.AdditionalSolarTimes.AstronomicalDusk),
                    CivilDawn = day.At(x => x.AdditionalSolarTimes.CivilDawn),
                    CivilDusk = day.At(x => x.AdditionalSolarTimes.CivilDusk),
                    SunRise = sunrise,
                    Noon = day.SolarNoon,
                    SunSet = sunset,
                    NauticalDawn = day.At(x => x.AdditionalSolarTimes.NauticalDawn),
                    NauticalDusk = day.At(x => x.AdditionalSolarTimes.NauticalDusk),
                    Daylength = dayLength,
                    MoonRise = day.At(x => x.MoonRise),
                    MoonSet = day.At(x => x.MoonSet),
                    MoonDistance = (int)celestial.MoonDistance.Kilometers,
                    Change = dayDiff,
                    Moonphase = $"{celestial.MoonIllum.PhaseName}   {moon}",
                    Timezone = $"{(daylightsaving ? localTimeZone.DaylightName : localTimeZone.StandardName)}",
                    Latitude = latitude,
                    Longitude = longitude,
                    Location = location
                };
                sunriseDetailList.Add(sunsetDetails);

                olddaylength = dayLength;
            }

            return sunriseDetailList;
        }

        /// <summary>Sun and moon data for one calendar day in the location's own time zone.</summary>
        private sealed class LocalDay
        {
            private readonly DateTime _date;
            private readonly TimeZoneInfo _timeZone;
            private readonly List<(Celestial Celestial, TimeSpan Offset)> _views = new();

            public LocalDay(double latitude, double longitude, DateTime date, TimeZoneInfo timeZone)
            {
                _date = DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified);
                _timeZone = timeZone;
                Noon = _date.AddHours(12);

                // The offset at noon applies to the whole day, except on days when the clocks change.
                var coordinate = new Coordinate(latitude, longitude, date);
                foreach (var time in new[] { Noon, _date, _date.AddDays(1) })
                {
                    var offset = timeZone.GetUtcOffset(time);
                    if (!_views.Exists(v => v.Offset == offset))
                        _views.Add((coordinate.Celestial_LocalTime(offset.TotalHours), offset));
                }

                // Only the time of day: near the date line the calculated noon can carry the wrong date.
                var solarTimes = new SolarTimes(new DateTimeOffset(Noon, _views[0].Offset), latitude, longitude);
                SolarNoon = _date + solarTimes.SolarNoon.TimeOfDay;

                SunRise = At(x => x.SunRise);
                SunSet = At(x => x.SunSet);
                DayLength = GetDayLength();
            }

            /// <summary>12:00 local time.</summary>
            public DateTime Noon { get; }
            public DateTime SolarNoon { get; }
            public Celestial Celestial => _views[0].Celestial;
            public DateTime? SunRise { get; }
            public DateTime? SunSet { get; }
            public TimeSpan DayLength { get; }

            /// <summary>Local time of an event, or null if it doesn't happen on this day.</summary>
            public DateTime? At(Func<Celestial, DateTime?> pick)
            {
                foreach (var (celestial, offset) in _views)
                {
                    if (pick(celestial) is not { } time)
                        continue;

                    var utc = DateTime.SpecifyKind(time - offset, DateTimeKind.Utc);
                    var local = DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(utc, _timeZone), DateTimeKind.Unspecified);
                    if (local.Date == _date)
                        return local;
                }

                return null;
            }

            private TimeSpan GetDayLength()
            {
                var fullDay = TimeSpan.FromDays(1);

                if (SunRise is { } rise && SunSet is { } set)
                {
                    // Near midnight sun, the sun can set just after midnight and rise again later that day.
                    return set >= rise ? set - rise : fullDay + (set - rise);
                }

                if ((SunRise ?? SunSet) is not { } only)
                    return Celestial.SunCondition == CelestialStatus.UpAllDay ? fullDay : TimeSpan.Zero;

                // Only one of them falls on this day: the day is symmetric around solar noon.
                var half = SunRise.HasValue ? SolarNoon - only : only - SolarNoon;
                if (half < TimeSpan.Zero)
                    half += fullDay;

                return half * 2 < fullDay ? half * 2 : fullDay;
            }
        }
    }
}
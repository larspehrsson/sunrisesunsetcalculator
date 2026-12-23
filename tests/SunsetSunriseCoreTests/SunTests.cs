using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace SunsetSunriseCore.Tests
{
    // Expected times come from an independent astronomy library (PyEphem).
    [TestClass]
    public class SunTests
    {
        private const string Copenhagen = "55.67;12.56";
        private const string NewYork = "40.71;-74.0";
        private const string Reykjavik = "64.15;-21.94";
        private const string Tromso = "69.65;18.96";

        private static List<SunsetSunriseDetails> Days(string place, DateTime now)
        {
            var (latitude, longitude) = Parse(place);
            return SunriseCalculator.Udtræk(latitude, longitude, "Test", now);
        }

        private static SunsetSunriseDetails Day(string place, DateTime day, int fetchHour = 12) =>
            Days(place, day.Date.AddHours(fetchHour).AddMinutes(30)).Single(d => d.Date.Date == day.Date);

        // The unfolded calendar text of one day's event.
        private static string Event(string place, DateTime day)
        {
            var (latitude, longitude) = Parse(place);
            string calendar = Sun.data(latitude, longitude, "Test", day.Date.AddHours(12)).Replace("\r\n ", "");
            return calendar.Split("BEGIN:VEVENT").Single(e => e.Contains($"DTSTART;VALUE=DATE:{day:yyyyMMdd}"));
        }

        private static (double, double) Parse(string place)
        {
            var parts = place.Split(';').Select(p => double.Parse(p, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            return (parts[0], parts[1]);
        }

        private static void AssertTime(string expected, DateTime? actual)
        {
            Assert.IsNotNull(actual);
            var difference = (actual.Value - DateTime.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)).Duration();
            Assert.IsTrue(difference < TimeSpan.FromMinutes(5), $"Expected about {expected}, got {actual:yyyy-MM-dd HH:mm}");
        }

        [TestMethod]
        [DataRow(Copenhagen)]
        [DataRow(NewYork)]
        [DataRow(Reykjavik)]
        [DataRow(Tromso)]
        [DataRow("-37.815018;144.946014")] // Torquay
        [DataRow("1.87;-157.4")]           // Kiritimati, UTC+14
        public void EventsAreOnTheirOwnDay(string place)
        {
            foreach (int month in new[] { 1, 3, 6, 10 })
            foreach (var d in Days(place, new DateTime(2026, month, 15, 23, 30, 0)))
            foreach (var time in new[] { d.SunRise, d.SunSet, d.Noon, d.MoonRise, d.MoonSet, d.CivilDawn, d.CivilDusk })
                Assert.IsTrue(time == null || time.Value.Date == d.Date.Date, $"{time} is not on {d.Date:yyyy-MM-dd}");
        }

        [TestMethod]
        public void DayWithoutMoonsetSaysSo()
        {
            var day = new DateTime(2026, 12, 17);
            Assert.IsNull(Day(Copenhagen, day).MoonSet);

            string text = Event(Copenhagen, day);
            StringAssert.Contains(text, @" MoonRise\n No moonset today\n");
            StringAssert.Contains(text, "No moonset today<br />");
        }

        [TestMethod]
        public void DayWithoutMoonriseSaysSo()
        {
            var day = new DateTime(2026, 12, 30);
            Assert.IsNull(Day(Copenhagen, day).MoonRise);
            StringAssert.Contains(Event(Copenhagen, day), @" MoonSet\n No moonrise today\n");
        }

        [TestMethod]
        public void MoonEventsAreInTimeOrder()
        {
            var day = new DateTime(2026, 12, 25);
            var details = Day(Copenhagen, day);
            Assert.IsTrue(details.MoonSet < details.MoonRise);

            string text = Event(Copenhagen, day);
            Assert.IsTrue(text.IndexOf(" MoonSet", StringComparison.Ordinal) < text.IndexOf(" MoonRise", StringComparison.Ordinal));
        }

        [TestMethod]
        public void DuskThatNeverComesIsLeftOut()
        {
            string text = Event(Copenhagen, new DateTime(2026, 6, 14));
            StringAssert.Contains(text, "Civil dusk");
            Assert.IsFalse(text.Contains("Nautical"));
            Assert.IsFalse(text.Contains("Astronomical"));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(6)]
        [DataRow(12)]
        [DataRow(23)]
        public void ClockChangeDaysDoNotDependOnFetchTime(int hour)
        {
            var spring = Day(Copenhagen, new DateTime(2026, 3, 29), hour);
            AssertTime("2026-03-29 06:49", spring.SunRise);
            AssertTime("2026-03-29 19:41", spring.SunSet);
            AssertTime("2026-03-29 15:16", spring.MoonRise);
            AssertTime("2026-03-29 05:58", spring.MoonSet);
            Assert.IsTrue(spring.DaylightSaving);

            var autumn = Day(NewYork, new DateTime(2026, 11, 1), hour);
            AssertTime("2026-11-01 06:26", autumn.SunRise);
            AssertTime("2026-11-01 23:14", autumn.MoonRise);
            AssertTime("2026-11-01 13:07", autumn.MoonSet);
            Assert.IsFalse(autumn.DaylightSaving);
        }

        [TestMethod]
        [DataRow(Copenhagen, "2026-12-17 12:05:50")]
        [DataRow("1.87;-157.4", "2026-12-17 12:25:25")] // Kiritimati, UTC+14
        public void SolarNoonIsAccurateAndOnTheRightDate(string place, string expected)
        {
            var noon = DateTime.Parse(expected, System.Globalization.CultureInfo.InvariantCulture);
            Assert.IsTrue((Day(place, noon.Date).Noon.Value - noon).Duration() < TimeSpan.FromSeconds(40));
        }

        [TestMethod]
        public void SunsetAfterMidnightGivesRealDayLength()
        {
            var day = Day(Reykjavik, new DateTime(2026, 6, 15));
            Assert.IsNull(day.SunSet);
            Assert.AreEqual(21.0, day.Daylength.TotalHours, 0.2);
        }

        [TestMethod]
        [DataRow(5, 20, 24, "Sun up all day", "24 h 0 min 0 s")]
        [DataRow(12, 20, 0, "Sun down all day", "0 h 0 min 0 s")]
        public void PolarDaysAreDescribed(int month, int dayOfMonth, int hours, string summary, string length)
        {
            var date = new DateTime(2026, month, dayOfMonth);
            var day = Day(Tromso, date);
            Assert.IsNull(day.SunRise);
            Assert.IsNull(day.SunSet);
            Assert.AreEqual(TimeSpan.FromHours(hours), day.Daylength);
            StringAssert.Contains(day.Summary, summary);
            StringAssert.Contains(Event(Tromso, date), length);
        }

        [TestMethod]
        [DataRow(5)]
        [DataRow(7)]
        [DataRow(11)]
        [DataRow(1)]
        public void DayLengthChangesSmoothlyAroundPolarDays(int month)
        {
            foreach (var d in Days(Tromso, new DateTime(2026, month, 10, 12, 0, 0)))
            {
                Assert.IsTrue(d.Daylength >= TimeSpan.Zero && d.Daylength <= TimeSpan.FromDays(1), $"{d.Date:yyyy-MM-dd}: {d.Daylength}");
                Assert.IsTrue(d.Change.Duration() < TimeSpan.FromMinutes(90), $"{d.Date:yyyy-MM-dd}: change {d.Change}");
            }
        }

        [TestMethod]
        public void LocalTimesAreNotMarkedAsUtcInJson()
        {
            var day = Day(Copenhagen, new DateTime(2026, 12, 25));
            Assert.IsFalse(JsonSerializer.Serialize(new { day.SunRise, day.Noon, day.MoonRise, day.MoonSet, day.CivilDawn }).Contains('Z'));
        }

        [TestMethod]
        public void AlwaysReturns67Days()
        {
            var now = new DateTime(2026, 12, 23, 13, 0, 0);
            var days = Days(Copenhagen, now);
            Assert.HasCount(67, days);
            Assert.AreEqual(now.AddDays(-6), days[0].Date);
            Assert.AreEqual(now.AddDays(60), days[^1].Date);
        }
    }
}

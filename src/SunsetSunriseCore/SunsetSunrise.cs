using System;

namespace SunsetSunriseCore
{
    public class SunsetSunriseDetails
    {
        public DateTime Date { get; set; }
        public bool DaylightSaving { get; set; }
        public string DaylightSavingName { get; set; }
        public string Summary { get; set; }
        public DateTime? AstronomicalDawn { get; set; }
        public DateTime? NauticalDawn { get; set; }
        public DateTime? CivilDawn { get; set; }
        public DateTime? SunRise { get; set; }
        public DateTime? Noon { get; set; }
        public DateTime? SunSet { get; set; }
        public DateTime? CivilDusk { get; set; }
        public DateTime? NauticalDusk { get; set; }
        public DateTime? AstronomicalDusk { get; set; }
        public TimeSpan Daylength { get; set; }
        public TimeSpan Change { get; set; }
        public DateTime? MoonRise { get; set; }
        public DateTime? MoonSet { get; set; }
        public int MoonDistance { get; set; }
        public string Moonphase { get; set; }
        public string Timezone { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public string Location { get; set; }
    }
}
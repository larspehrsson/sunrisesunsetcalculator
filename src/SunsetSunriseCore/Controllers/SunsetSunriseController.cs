using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;

namespace SunsetSunriseCore.Controllers
{
    [ApiController]
    [Route("[controller]")]
    [EnableRateLimiting("api")]
    public class SunsetSunriseController : ControllerBase
    {
        private const int MaxCoordinateLength = 32;

        // Allow Unicode letters/marks, digits, spaces, and common place-name punctuation; exclude CR/LF/tabs and control chars.
        private static readonly Regex SafeLocationRegex = new(
            @"^[\p{L}\p{M}\p{N} \-_.,'()]{1,64}$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(100));

        private readonly ILogger<SunsetSunriseController> _logger;

        public SunsetSunriseController(ILogger<SunsetSunriseController> logger)
        {
            _logger = logger;
        }

        [HttpGet("GetSunData/{latitude}/{longitude}/{location}")]
        public IActionResult GetSunData(string latitude, string longitude, string location)
        {
            if (!TryValidateInputs(latitude, longitude, location, out double lat, out double lon, out string cleanLocation, out string error))
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Invalid request parameters",
                    Detail = error,
                    Status = 400
                });
            }

            string data = Sun.data(lat, lon, cleanLocation);
            byte[] byteArray = Encoding.UTF8.GetBytes(data);

            return File(byteArray, "text/calendar; charset=utf-8", "data.ics");
        }

        /// <summary>
        /// Get the sunrise and sunset times for a specific location.
        /// </summary>
        /// <param name="latitude">Latitude for the requested location (-90 to 90)</param>
        /// <param name="longitude">Longitude for the requested location (-180 to 180)</param>
        /// <param name="location">Name for the location</param>
        /// <returns>JSON data for the requested location</returns>
        [HttpGet("GetSunDataJSON/{latitude}/{longitude}/{location}")]
        public ActionResult<IEnumerable<SunsetSunriseDetails>> GetSunDataDetails(string latitude, string longitude, string location)
        {
            if (!TryValidateInputs(latitude, longitude, location, out double lat, out double lon, out string cleanLocation, out string error))
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Invalid request parameters",
                    Detail = error,
                    Status = 400
                });
            }

            var data = Sun.dataList(lat, lon, cleanLocation);
            return Ok(data.ToArray());
        }

        private static bool TryValidateInputs(
            string latitude,
            string longitude,
            string location,
            out double lat,
            out double lon,
            out string cleanLocation,
            out string error)
        {
            lat = 0;
            lon = 0;
            cleanLocation = string.Empty;

            if (string.IsNullOrWhiteSpace(latitude) || latitude.Length > MaxCoordinateLength ||
                !double.TryParse(
                    latitude.Replace(',', '.'),
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out lat) ||
                !double.IsFinite(lat) ||
                lat is < -90.0 or > 90.0)
            {
                error = "Latitude must be a valid decimal number between -90 and 90.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(longitude) || longitude.Length > MaxCoordinateLength ||
                !double.TryParse(
                    longitude.Replace(',', '.'),
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out lon) ||
                !double.IsFinite(lon) ||
                lon is < -180.0 or > 180.0)
            {
                error = "Longitude must be a valid decimal number between -180 and 180.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(location))
            {
                error = "Location must be provided.";
                return false;
            }

            string trimmedLocation = location.Trim();
            if (trimmedLocation.Length == 0 || !SafeLocationRegex.IsMatch(trimmedLocation))
            {
                error = "Location must be 1-64 characters and contain only letters, digits, spaces, and basic punctuation.";
                return false;
            }

            cleanLocation = trimmedLocation;
            error = string.Empty;
            return true;
        }
    }
}
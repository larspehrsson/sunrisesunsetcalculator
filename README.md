# Sunrise/Sunset Calculator

A small ASP.NET Core service that calculates sun and moon times for any place on earth. You can subscribe to the result from your calendar app, or get it as JSON.

Each calendar covers 67 days, from 6 days ago to 60 days ahead, with one all-day event per day:

```
☀️ ↑ 08:35, ↓ 15:38 🌓
```

The event description has the details:

- sunrise, solar noon and sunset
- civil, nautical and astronomical dawn and dusk
- day length, and the change since the day before
- moonrise, moonset, moon phase and distance to the moon

All times are in the location's own time zone, which is found from the coordinates.

## API

| Endpoint | Returns |
|---|---|
| `GET /SunsetSunrise/GetSunData/{latitude}/{longitude}/{location}` | iCalendar file (`.ics`) |
| `GET /SunsetSunrise/GetSunDataJSON/{latitude}/{longitude}/{location}` | The same data as JSON |
| `GET /swagger` | Interactive API documentation |

- `latitude` is from -90 to 90 and `longitude` from -180 to 180. Both `.` and `,` work as decimal separator.
- `location` is the name shown in the calendar: up to 64 letters, digits, spaces and basic punctuation.
- Each client IP address can make 60 requests per minute.

Try it live at <https://sunrise.pehrsson.au/swagger>.

Example for Copenhagen:

```
https://sunrise.pehrsson.au/SunsetSunrise/GetSunData/55.67/12.56/Copenhagen
```

To subscribe, add a URL like that as an internet calendar in Apple Calendar, Google Calendar or Outlook. Google and Outlook.com fetch it from their own servers, so if you host the service yourself, it must be reachable from the internet.

## Running it

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```sh
dotnet run --project src/SunsetSunriseCore
```

This starts the service on <http://localhost:58552/swagger>. Outside development it listens on port 80, unless you set `ASPNETCORE_URLS`.

### Docker

Publish the app and run it in the standard ASP.NET Core image:

```sh
dotnet publish src/SunsetSunriseCore -c Release -r linux-x64 --self-contained false -o publish
docker run -d --name sunsetcalculator -p 5000:80 \
  -v "$PWD/publish:/app" -w /app \
  -e ASPNETCORE_URLS=http://+:80 \
  mcr.microsoft.com/dotnet/aspnet:11.0 ./SunsetSunriseCore
```

Use `-r linux-arm64` on an ARM machine.

`build.sh` is the author's own deploy script. It publishes the app, copies it to the server over SSH, restarts the container and checks that it works. To use it yourself, put `DEPLOY_HOST=user@host` in a `.env` file and check the other settings at the top of the script.

## Usage log

Every API request is written to the console, so it shows up in `docker logs` (times are UTC):

```
2026-12-23 02:30:00Z info: SunsetSunriseCore.UsageLogMiddleware[0] 203.0.113.5 GET /SunsetSunrise/GetSunData/55.67/12.56/Copenhagen -> 200 in 45 ms, "iOS/26.0 dataaccessd/1.0"
```

Behind a reverse proxy, the proxy must send `X-Forwarded-For`, otherwise the log shows the proxy's address. The header is only trusted from private network addresses.

IP addresses and coordinates can be personal data, so keep that in mind if you host this for others.

## Tests

```sh
dotnet test
```

The expected times in the tests come from an independent astronomy library, [PyEphem](https://rhodesmill.org/pyephem/).

## Good to know

- The moon rises about 50 minutes later each day, so some days have no moonrise or no moonset. The calendar says so on those days.
- Near the poles, the title says "Sun up all day" or "Sun down all day" when the sun doesn't rise or set. In the days around those periods, sunrise and sunset can be 10–15 minutes off or missing.

## Project layout

```
src/SunsetSunriseCore/          the service
tests/SunsetSunriseCoreTests/   the tests
build.sh                        deploy script
```

## Built with

- [CoordinateSharp](https://github.com/Tronald/CoordinateSharp): sun and moon calculations
- [SolarCalculator](https://www.nuget.org/packages/SolarCalculator): solar noon
- [GeoTimeZone](https://github.com/mattjohnsonpint/GeoTimeZone) and [TimeZoneConverter](https://github.com/mattjohnsonpint/TimeZoneConverter): time zone from coordinates

## License

The code in this repository is under the [MIT License](LICENSE). The libraries have their own licenses. In particular, CoordinateSharp is available under AGPL 3.0 or a commercial license, so check its terms before you host or redistribute this service.

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace SunsetSunriseCore.Tests
{
    [TestClass]
    public class UsageLogTests
    {
        private const string Calendar = "/SunsetSunrise/GetSunData/55.67/12.56/Copenhagen";

        private sealed class LogCollector : ILoggerProvider, ILogger
        {
            public ConcurrentQueue<string> Lines { get; } = new();
            public ILogger CreateLogger(string category) => category.EndsWith("UsageLogMiddleware") ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
            public IDisposable BeginScope<TState>(TState state) => null;
            public bool IsEnabled(LogLevel level) => true;
            public void Log<TState>(LogLevel level, EventId id, TState state, Exception error, Func<TState, Exception, string> format) => Lines.Enqueue(format(state, error));
            public void Dispose() { }
        }

        private static async Task<string[]> Request(string path, string peer, string forwardedFor = null, string userAgent = "Test/1.0")
        {
            var log = new LogCollector();
            using var host = await new HostBuilder()
                .ConfigureLogging(l => l.AddProvider(log))
                .ConfigureWebHost(w => w.UseTestServer().UseStartup<Startup>())
                .StartAsync();

            var response = await host.GetTestServer().SendAsync(c =>
            {
                c.Request.Method = "GET";
                c.Request.Path = path;
                c.Request.Headers.UserAgent = userAgent;
                if (forwardedFor != null)
                    c.Request.Headers["X-Forwarded-For"] = forwardedFor;
                c.Connection.RemoteIpAddress = IPAddress.Parse(peer);
            });

            // The log line is written after the response is complete, so wait for the whole request to end.
            await response.Response.Body.CopyToAsync(System.IO.Stream.Null);
            await host.StopAsync();
            return log.Lines.ToArray();
        }

        [TestMethod]
        [DataRow("203.0.113.5", null, "203.0.113.5", DisplayName = "Direct")]
        [DataRow("::ffff:203.0.113.5", null, "203.0.113.5", DisplayName = "IPv4 written as IPv6")]
        [DataRow("::ffff:10.0.0.1", "203.0.113.5", "203.0.113.5", DisplayName = "Through a local proxy")]
        [DataRow("10.0.0.1", "1.2.3.4, 203.0.113.5", "203.0.113.5", DisplayName = "Fake address sent through the proxy")]
        [DataRow("203.0.113.5", "1.2.3.4", "203.0.113.5", DisplayName = "Fake address sent directly")]
        public async Task LogsTheVisitorsAddress(string peer, string forwardedFor, string expected)
        {
            string line = (await Request(Calendar, peer, forwardedFor)).Single();
            StringAssert.StartsWith(line, $"{expected} GET {Calendar} -> 200 ");
            StringAssert.Contains(line, "\"Test/1.0\"");
        }

        [TestMethod]
        public async Task LogsRejectedRequests()
        {
            string line = (await Request("/SunsetSunrise/GetSunData/99/0/x", "203.0.113.5")).Single();
            StringAssert.Contains(line, "-> 400 ");
        }

        [TestMethod]
        public async Task ClientTextCannotAddLogLines()
        {
            string line = (await Request("/SunsetSunrise/GetSunData/1/1/a\nb", "203.0.113.5", userAgent: "x\u001b[31m\ny")).Single();
            Assert.IsFalse(line.Any(char.IsControl), line);
        }

        [TestMethod]
        [DataRow("/swagger/index.html")]
        [DataRow("/wp-login.php")]
        public async Task OtherPagesAreNotLogged(string path)
        {
            Assert.IsEmpty(await Request(path, "203.0.113.5"));
        }
    }
}

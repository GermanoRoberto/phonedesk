using System.Net;
using System.Text;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class CalendarAddressTests
{
    private static string Event(DateTime utc) =>
        $"BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nUID:1\r\nSUMMARY:Dentista\r\nDTSTART:{utc:yyyyMMdd'T'HHmmss'Z'}\r\nDTEND:{utc.AddHours(1):yyyyMMdd'T'HHmmss'Z'}\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";

    private static async Task<CalendarTestResult> Serve(int status, string body)
    {
        var port = Random.Shared.Next(20000, 60000);
        using var server = new HttpListener();
        server.Prefixes.Add($"http://127.0.0.1:{port}/");
        server.Start();
        var answer = Task.Run(async () =>
        {
            var c = await server.GetContextAsync();
            c.Response.StatusCode = status;
            await c.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body));
            c.Response.Close();
        });
        var r = await CalendarMonitor.TestAsync($"http://127.0.0.1:{port}/basic.ics", CancellationToken.None);
        await answer;
        return r;
    }

    [Fact]
    public async Task CountsTheNextEvents() => Assert.Equal(new("ok", 1), await Serve(200, Event(DateTime.UtcNow.AddDays(2))));

    [Fact]
    public async Task AWorkingCalendarMayBeEmpty() => Assert.Equal(new("ok", 0), await Serve(200, Event(DateTime.UtcNow.AddDays(-5))));

    [Fact]
    public async Task AWebPageIsNotACalendar() => Assert.Equal("not-ical", (await Serve(200, "<!doctype html><html></html>")).Status);

    [Fact]
    public async Task ReportsTheHttpError() => Assert.Equal(new("http", 0, 404), await Serve(404, ""));

    [Theory]
    [InlineData(null)]
    [InlineData("minha agenda")]
    [InlineData("https://")]
    public async Task RefusesWhatIsNotAnAddress(string? address) =>
        Assert.Equal("bad-address", (await CalendarMonitor.TestAsync(address, CancellationToken.None)).Status);

    [Fact]
    public void TheTestIsNotOpenToTheNetwork() => Assert.False(Lan.AllowedOverLan("/api/calendar-test"));
}

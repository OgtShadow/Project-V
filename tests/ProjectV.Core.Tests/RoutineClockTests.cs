using ProjectV.Contracts;
using ProjectV.Core.Routines;

namespace ProjectV.Tests;

public class RoutineClockTests
{
    private static readonly TimeZoneInfo Poland = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    [Theory]
    [InlineData("2027-01-02T12:00+01:00", "1,2,3,4,5", "08:00", "2027-01-04T08:00+01:00")] // Saturday
    [InlineData("2027-01-04T07:59+01:00", "1,2,3,4,5", "8:00", "2027-01-04T08:00+01:00")]
    [InlineData("2027-01-04T08:00+01:00", "1", "08:00", "2027-01-11T08:00+01:00")] // just started
    [InlineData("2027-01-04T08:00+01:00", "7", "08:00", "2027-01-10T08:00+01:00")]
    [InlineData("2027-03-27T12:00+01:00", "7", "08:00", "2027-03-28T08:00+02:00")] // the clocks go forward that night
    [InlineData("2027-03-27T12:00+01:00", "7", "02:15", "2027-03-28T03:15+02:00")] // there is no such time
    public void Finds_the_next_time(string from, string days, string time, string expected) =>
        Assert.Equal(DateTimeOffset.Parse(expected), RoutineClock.NextAfter(new RoutineSchedule([.. days.Split(',').Select(int.Parse)], time), DateTimeOffset.Parse(from), Poland));

    [Theory]
    [InlineData("25:00")]
    [InlineData("rano")]
    public void Refuses_a_wrong_time(string time) => Assert.Null(RoutineClock.NextAfter(new([1], time), DateTimeOffset.UtcNow, Poland));
}

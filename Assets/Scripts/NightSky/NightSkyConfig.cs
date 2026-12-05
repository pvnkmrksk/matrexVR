using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>
/// Observer, clock, horizon-mask, and celestial-orientation settings for arbitrary Earth night-sky stimuli.
/// Includes an offline bidirectional IANA &lt;-&gt; Windows timezone map for cross-platform reliability.
/// </summary>
[Serializable]
public sealed class NightSkyConfig
{
    public bool enabled = true;
    public double latitude = 47.6896; // University of Konstanz, Universitaetsstrasse 10.
    public double longitude = 9.1881; // East positive.
    public string timeZoneId = "Europe/Berlin";
    public double? utcOffsetHours;    // Preferred fixed offset: 11 = UTC+11; 5.5 = UTC+05:30.
    public int? utcOffsetMinutes;
    public string date;               // yyyy-MM-dd; absent means today's date in the selected zone.
    public string localTime = "now";  // now or HH:mm[:ss]; absent/blank also means now.
    public bool advanceWithRealTime = true;
    public int updateIntervalMinutes = 30;
    public bool roundToInterval = false;
    public float northYawDegrees;     // Geographic north clockwise from Unity +Z.
    public Vector3Config skyEulerOffset; // Optional 3D celestial sphere Euler offset (e.g. x=180 for inverted sky).
    public float exposure = 1;
    public float faintDetailCutoff;   // Linear source brightness; zero preserves all detail.
    public bool maskBelowHorizon = true;
    public float horizonMaskDegrees = 0f; // Elevation cutoff in [-90, 90] deg when masking horizon.
    public int imageWidth = 4096;

    private static readonly (string Iana, string Windows)[] TimeZonePairs =
    {
        ("UTC", "UTC"),
        ("Etc/UTC", "UTC"),
        ("Etc/GMT", "UTC"),
        ("GMT", "GMT Standard Time"),
        ("Europe/London", "GMT Standard Time"),
        ("Europe/Dublin", "GMT Standard Time"),
        ("Europe/Lisbon", "GMT Standard Time"),
        ("Europe/Berlin", "W. Europe Standard Time"),
        ("Europe/Zurich", "W. Europe Standard Time"),
        ("Europe/Vienna", "W. Europe Standard Time"),
        ("Europe/Rome", "W. Europe Standard Time"),
        ("Europe/Amsterdam", "W. Europe Standard Time"),
        ("Europe/Stockholm", "W. Europe Standard Time"),
        ("Europe/Oslo", "W. Europe Standard Time"),
        ("Europe/Paris", "Romance Standard Time"),
        ("Europe/Madrid", "Romance Standard Time"),
        ("Europe/Brussels", "Romance Standard Time"),
        ("Europe/Copenhagen", "Romance Standard Time"),
        ("Europe/Warsaw", "Central European Standard Time"),
        ("Europe/Prague", "Central Europe Standard Time"),
        ("Europe/Budapest", "Central Europe Standard Time"),
        ("Europe/Athens", "GTB Standard Time"),
        ("Europe/Helsinki", "FLE Standard Time"),
        ("Europe/Istanbul", "Turkey Standard Time"),
        ("Europe/Moscow", "Russian Standard Time"),
        ("Africa/Johannesburg", "South Africa Standard Time"),
        ("Africa/Windhoek", "Namibia Standard Time"),
        ("Africa/Cairo", "Egypt Standard Time"),
        ("Africa/Nairobi", "E. Africa Standard Time"),
        ("Africa/Lagos", "W. Central Africa Standard Time"),
        ("Africa/Casablanca", "Morocco Standard Time"),
        ("America/New_York", "Eastern Standard Time"),
        ("America/Toronto", "Eastern Standard Time"),
        ("America/Chicago", "Central Standard Time"),
        ("America/Mexico_City", "Central Standard Time (Mexico)"),
        ("America/Denver", "Mountain Standard Time"),
        ("America/Phoenix", "US Mountain Standard Time"),
        ("America/Los_Angeles", "Pacific Standard Time"),
        ("America/Vancouver", "Pacific Standard Time"),
        ("America/Anchorage", "Alaskan Standard Time"),
        ("Pacific/Honolulu", "Hawaiian Standard Time"),
        ("America/Halifax", "Atlantic Standard Time"),
        ("America/Sao_Paulo", "E. South America Standard Time"),
        ("America/Argentina/Buenos_Aires", "Argentina Standard Time"),
        ("America/Santiago", "Pacific SA Standard Time"),
        ("America/Bogota", "SA Pacific Standard Time"),
        ("America/Lima", "SA Pacific Standard Time"),
        ("America/Panama", "SA Pacific Standard Time"),
        ("Asia/Jerusalem", "Israel Standard Time"),
        ("Asia/Dubai", "Arabian Standard Time"),
        ("Asia/Riyadh", "Arab Standard Time"),
        ("Asia/Tehran", "Iran Standard Time"),
        ("Asia/Karachi", "Pakistan Standard Time"),
        ("Asia/Kolkata", "India Standard Time"),
        ("Asia/Calcutta", "India Standard Time"),
        ("Asia/Kathmandu", "Nepal Standard Time"),
        ("Asia/Dhaka", "Bangladesh Standard Time"),
        ("Asia/Bangkok", "SE Asia Standard Time"),
        ("Asia/Jakarta", "SE Asia Standard Time"),
        ("Asia/Singapore", "Singapore Standard Time"),
        ("Asia/Kuala_Lumpur", "Singapore Standard Time"),
        ("Asia/Hong_Kong", "China Standard Time"),
        ("Asia/Shanghai", "China Standard Time"),
        ("Asia/Taipei", "Taipei Standard Time"),
        ("Asia/Seoul", "Korea Standard Time"),
        ("Asia/Tokyo", "Tokyo Standard Time"),
        ("Australia/Sydney", "AUS Eastern Standard Time"),
        ("Australia/Melbourne", "AUS Eastern Standard Time"),
        ("Australia/Canberra", "AUS Eastern Standard Time"),
        ("Australia/Brisbane", "E. Australia Standard Time"),
        ("Australia/Hobart", "Tasmania Standard Time"),
        ("Australia/Adelaide", "Cen. Australia Standard Time"),
        ("Australia/Darwin", "AUS Central Standard Time"),
        ("Australia/Perth", "W. Australia Standard Time"),
        ("Pacific/Auckland", "New Zealand Standard Time")
    };

    private static readonly Dictionary<string, List<string>> FallbackMap = BuildFallbackMap();

    private static Dictionary<string, List<string>> BuildFallbackMap()
    {
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (iana, windows) in TimeZonePairs)
        {
            if (!map.TryGetValue(iana, out var winList)) map[iana] = winList = new List<string>();
            if (!winList.Contains(windows)) winList.Add(windows);

            if (!map.TryGetValue(windows, out var ianaList)) map[windows] = ianaList = new List<string>();
            if (!ianaList.Contains(iana)) ianaList.Add(iana);
        }
        return map;
    }

    public void Validate()
    {
        if (!Finite(latitude) || latitude < -90 || latitude > 90 ||
            !Finite(longitude) || longitude < -180 || longitude > 180)
            throw new ArgumentException("nightSky latitude/longitude must be finite degrees in [-90,90]/[-180,180].");
        if (updateIntervalMinutes < 1 || updateIntervalMinutes > 60)
            throw new ArgumentException("nightSky updateIntervalMinutes must be between 1 and 60.");
        if (!Finite(northYawDegrees) || !Finite(exposure) || exposure <= 0 || exposure > 100)
            throw new ArgumentException("nightSky northYawDegrees must be finite and exposure must be in (0,100].");
        if (skyEulerOffset != null && (!Finite(skyEulerOffset.x) || !Finite(skyEulerOffset.y) || !Finite(skyEulerOffset.z)))
            throw new ArgumentException("nightSky skyEulerOffset angles must be finite degrees.");
        if (!Finite(horizonMaskDegrees) || horizonMaskDegrees < -90f || horizonMaskDegrees > 90f)
            throw new ArgumentException("nightSky horizonMaskDegrees must be in [-90, 90].");
        if (imageWidth != 1024 && imageWidth != 2048 && imageWidth != 4096)
            throw new ArgumentException("nightSky imageWidth must be 1024, 2048 or 4096 (height is half width).");
        if (utcOffsetMinutes.HasValue && Math.Abs((long)utcOffsetMinutes.Value) > 840)
            throw new ArgumentException("nightSky utcOffsetMinutes must be in [-840,840].");
        if (utcOffsetHours.HasValue && (!Finite(utcOffsetHours.Value) || Math.Abs(utcOffsetHours.Value) > 14 ||
            Math.Abs(utcOffsetHours.Value * 60 - Math.Round(utcOffsetHours.Value * 60)) > 1e-7))
            throw new ArgumentException("nightSky utcOffsetHours must be in [-14,14], in whole-minute increments (e.g. 5.5).");
        if (utcOffsetHours.HasValue && utcOffsetMinutes.HasValue)
            throw new ArgumentException("Supply only one of nightSky utcOffsetHours and utcOffsetMinutes.");
        if (!Finite(faintDetailCutoff) || faintDetailCutoff < 0 || faintDetailCutoff > 1)
            throw new ArgumentException("nightSky faintDetailCutoff must be in [0,1].");
    }

    public DateTimeOffset ResolveStartUtc(DateTimeOffset now)
    {
        Validate();
        bool currentClock = string.IsNullOrWhiteSpace(localTime) || string.Equals(localTime.Trim(), "now", StringComparison.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(date) && currentClock) return now.ToUniversalTime();
        TimeSpan? offset = FixedOffset;
        TimeZoneInfo zone = offset.HasValue ? null : FindTimeZone(timeZoneId);
        DateTime localNow = offset.HasValue
            ? now.ToOffset(offset.Value).DateTime
            : TimeZoneInfo.ConvertTime(now, zone).DateTime;
        DateTime day = string.IsNullOrWhiteSpace(date) ? localNow.Date
            : DateTime.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None);
        TimeSpan clock = currentClock ? localNow.TimeOfDay
            : DateTime.ParseExact(localTime, new[] { "HH:mm", "HH:mm:ss", "HH:mm:ss.FFFFFFF" },
                CultureInfo.InvariantCulture, DateTimeStyles.None).TimeOfDay;
        DateTime local = DateTime.SpecifyKind(day.Date + clock, DateTimeKind.Unspecified);
        if (offset.HasValue)
            return new DateTimeOffset(local, offset.Value).ToUniversalTime();
        if (zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local))
            throw new ArgumentException("nightSky local time is skipped or repeated by daylight saving. Supply utcOffsetHours to specify the intended instant.");
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone));
    }

    public DateTimeOffset SampleUtc(DateTimeOffset instant)
    {
        long interval = TimeSpan.TicksPerMinute * updateIntervalMinutes;
        long ticks = instant.UtcDateTime.Ticks;
        return new DateTimeOffset(ticks - ticks % interval + (ticks % interval >= interval / 2 ? interval : 0), TimeSpan.Zero);
    }

    public DateTimeOffset ObserverLocalTime(DateTimeOffset instant)
    {
        Validate();
        TimeSpan? offset = FixedOffset;
        return offset.HasValue
            ? instant.ToOffset(offset.Value)
            : TimeZoneInfo.ConvertTime(instant, FindTimeZone(timeZoneId));
    }

    private TimeSpan? FixedOffset => utcOffsetHours.HasValue
        ? TimeSpan.FromMinutes(Math.Round(utcOffsetHours.Value * 60))
        : utcOffsetMinutes.HasValue ? TimeSpan.FromMinutes(utcOffsetMinutes.Value) : (TimeSpan?)null;

    /// <summary>Resolve an IANA or Windows timezone identifier offline across macOS, Linux, and Windows Mono.</summary>
    public static TimeZoneInfo FindTimeZone(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("nightSky requires utcOffsetHours or timeZoneId for local calendar inputs.");

        string trimmed = id.Trim();
        if (string.Equals(trimmed, "UTC", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Etc/UTC", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Etc/GMT", StringComparison.OrdinalIgnoreCase))
            return TimeZoneInfo.Utc;

        try { return TimeZoneInfo.FindSystemTimeZoneById(trimmed); }
        catch (TimeZoneNotFoundException)
        {
            if (FallbackMap.TryGetValue(trimmed, out var candidates))
            {
                foreach (string alt in candidates)
                {
                    try { return TimeZoneInfo.FindSystemTimeZoneById(alt); }
                    catch (TimeZoneNotFoundException) { }
                }
            }
            throw new ArgumentException("Unknown nightSky timeZoneId '" + id + "'. Use utcOffsetHours or an OS-supported zone ID.");
        }
    }

    private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
}

using System.Globalization;
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Infrastructure.Api;

/// <summary>
/// An event as the API's create and update endpoints take it: a multipart form (EventCreateDto), like the SPA's
/// form sends it. Optional fields are left out when empty ("no deadline", "no limit", "no location").
/// </summary>
internal static class EventForm
{
    public static MultipartFormDataContent Create(EventSave save)
    {
        var form = new MultipartFormDataContent();
        void Add(string name, string value) => form.Add(new StringContent(value), name);

        Add("Title", save.Title);
        Add("Description", save.Description);
        Add("StartDateTime", Utc(save.StartDateTime));
        Add("EndDateTime", Utc(save.EndDateTime));
        if (save.ResponseDeadline is { } deadline)
        {
            Add("ResponseDeadline", Utc(deadline));
        }
        if (save.MaxAttendees is { } max)
        {
            Add("MaxAttendees", max.ToString(CultureInfo.InvariantCulture));
        }
        if (!string.IsNullOrWhiteSpace(save.LocationName))
        {
            Add("LocationName", save.LocationName);
        }
        if (save.Latitude is { } latitude && save.Longitude is { } longitude)
        {
            Add("Latitude", latitude.ToString("R", CultureInfo.InvariantCulture));
            Add("Longitude", longitude.ToString("R", CultureInfo.InvariantCulture));
        }
        for (var i = 0; i < save.RequiredRoles.Count; i++)
        {
            Add($"RequiredRoles[{i}]", save.RequiredRoles[i]);
        }
        for (var i = 0; i < save.OrganiserIds.Count; i++)
        {
            Add($"OrganiserIds[{i}]", save.OrganiserIds[i]);
        }
        if (save.PollId is { } pollId)
        {
            Add("PollId", pollId.ToString());
        }
        if (!string.IsNullOrEmpty(save.Repeat) && save.RepeatUntil is { } until)
        {
            Add("Repeat", save.Repeat);
            Add("RepeatUntil", until.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        return form;
    }

    /// <summary>ISO 8601 with a Z, like JavaScript's toISOString.</summary>
    private static string Utc(DateTime value) =>
        DateTime.SpecifyKind(value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value, DateTimeKind.Utc)
            .ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
}

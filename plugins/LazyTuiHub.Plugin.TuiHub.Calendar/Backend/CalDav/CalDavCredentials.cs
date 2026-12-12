using LazyTuiHub.Api.Calendar.V1;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record CalDavCredentials(CalDavAuthMode AuthMode, string Username, string Secret);

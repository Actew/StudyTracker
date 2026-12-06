# Dates, time zones and statistics

## Store in UTC, report in the user's calendar

Creation and session times are generated in UTC. PostgreSQL `timestamp with time zone`
columns store an instant, not the user's time zone, so pgAdmin may display them in the
connection's time zone. The API always returns UTC (`Z`) times.

Daily and weekly reports take an IANA time zone:

```http
GET /api/Study/stats/today?timeZoneId=Europe/Istanbul
GET /api/Study/stats/week?timeZoneId=Europe/Istanbul
```

Without `timeZoneId`, UTC is used. An invalid, empty or Windows-only name (such as
`Turkey Standard Time`) returns 400 with `errors.TimeZoneId`. There is no stored time zone on
the user profile yet; a frontend can send `Intl.DateTimeFormat().resolvedOptions().timeZone`.
The time zone does not change when a session happened, only which local day or week it belongs to.

## Day and week boundaries

- Today: from 00:00 to the next day's 00:00 in the user's local calendar.
- Week: a full calendar week from Monday 00:00 to the next Monday 00:00.
- The range is converted to UTC and queried as `SessionDate >= start && SessionDate < end`,
  so a session at exactly midnight belongs only to the day or week that starts then.
- Each local boundary is converted on its own; 24 hours or 7 days are never added in UTC.
  Around DST changes a day can be 23 or 25 hours and a week 167 or 169 hours.
- If midnight is skipped, the first valid local minute is used; if it happens twice, the
  earlier UTC instant is used, so the repeated hour is not lost.

Example: in Istanbul, 13 November 2026 is the UTC range from 12 November 21:00 (inclusive)
to 13 November 21:00 (exclusive). A new week starts when Sunday night turns into Monday 00:00.

`TimeZoneInfo` uses the operating system's time zone data, so keep the server's OS and time
zone updates current. IANA rules change with political decisions; see the
[IANA database](https://www.iana.org/time-zones) and
[.NET time zone support](https://devblogs.microsoft.com/dotnet/date-time-and-time-zone-enhancements-in-net-6/).
Offsets such as `+3` are never hard-coded.

## Daily and weekly response

`DateRangeStatsDto` returns:

| Field | Meaning |
| --- | --- |
| `totalSessions` | Number of sessions in the range |
| `totalFocusedMinutes` | Sum of their minutes |
| `totalStudies` | Number of distinct studies with at least one session in the range |
| `totalTargetMinutes` | Sum of those studies' current targets, each study counted once |
| `focusRate` | Total minutes / total target × 100 |
| `timeZoneId` | Time zone used for the calculation |
| `periodStartUtc` | Inclusive start of the range |
| `periodEndUtcExclusive` | Exclusive end of the range |

The current time is read once through `TimeProvider`, so tests can fix it.

## Focus rate target

The daily and weekly rate uses **the current targets of the studies worked on in that range**
only. Three sessions of the same study do not count its target three times. For example,
50 minutes across two studies with 60 and 40 minute targets is 50%. A study with no session
that day adds no target. This is not a daily plan completion rate; there is no separate daily
goal model yet.

Overall statistics use the current targets of all the user's studies, including studies with
no sessions. Category reports apply the same rule per category.

If the target total is zero, the rate is 0. The result is rounded to two decimals with
`Math.Round` (banker's rounding) and is not capped at 100%: 25 minutes against a 10 minute
target is 250%. Changing a target later also changes past rates; session minutes stay the
same. Statistics do not use historical target snapshots. The action history records study
update summaries, not the old and new target values.

## Archives and session time

Archiving does not remove history. Non-deleted sessions, study counts and targets of archived
studies still count in reports under the rules above, while active study lists keep hiding them.
Sessions with `DeletedAt != null` are excluded by the global StudySession query filter, including
from the period target selection. Restoring a session clears `DeletedAt` and keeps its original
`SessionDate`, so it counts in its original reporting period again. Restoring a study alone
does not restore its trashed sessions. Other users' data is never included.

A session only has `SessionDate` and minutes, not a start and end time. All of its minutes go
to the local day of the moment it was recorded; a session that crosses midnight is not split.
That would need a separate start/end model.

## Tests

`StatisticsTests` runs against its own temporary PostgreSQL database and drops it afterwards;
`ReportingCalendarTests` needs no database. Use the test connection from the README:

```powershell
dotnet test --project tests/StudyTracker.API.Tests --filter-class "*StatisticsTests" --filter-class "*ReportingCalendarTests"
```

With a fixed clock they cover both sides of midnight, the exact boundary, Monday and year
changes, 23/25 hour days, 167/169 hour weeks, skipped and repeated midnights, empty data, zero
targets, rates above 100%, target changes, archives and user isolation. The API tests also
check the time zone parameter, 400 responses for invalid values and the JSON/Swagger contract.

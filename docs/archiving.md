# Archiving studies

Apply the migrations to the target database first:

```powershell
dotnet ef database update
```

`AddStudyArchiving` leaves existing studies with `IsArchived = false` and removes the cascade
delete between categories and studies. It does not delete any rows.

| Request | Behavior |
|---|---|
| `DELETE /api/Study/{id}` | Archives the user's study and keeps the study and its sessions. Repeating it also returns 204. |
| `GET /api/Study` | Lists active studies by default. |
| `GET /api/Study?isArchived=true` | Lists the user's archived studies with paging, search and filters. |
| `POST /api/Study/{id}/restore` | Restores the user's study. Repeating it also returns 204. |

Archiving or restoring another user's study returns 404. An archived study does not appear in
the detail endpoint or the active list, cannot be updated and cannot get new sessions until it
is restored. Its past sessions stay visible.

Statistics are historical: archived studies and their sessions still count in the overall,
daily, weekly and category reports. `IsCompleted` and `IsArchived` are independent.

Deleting a category that has active or archived studies returns 409. The database foreign key
also prevents history from being deleted through a category.

Tests: `tests/StudyTracker.API.Tests/Services/ArchiveTests.cs` and `Api/StudyEndpointTests.cs`.

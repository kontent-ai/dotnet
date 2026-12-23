# Kontent.Ai.Subscription

All notable changes to this package are documented here.

## Unreleased

### Added

- **Client for the Subscription API.**

  Register it with `services.AddSubscriptionClient(...)` or build it with `SubscriptionClient.Create(...)`. Calls
  return a `SubscriptionResult<T>` instead of throwing. The client can:

  - list and get projects (`ListProjectsAsync`, `ListProjectsPageAsync`, `GetProjectAsync`)
  - create, rename, archive, restore and delete projects (`CreateProjectAsync`, `UpdateProjectAsync`,
    `ArchiveProjectAsync`, `RestoreProjectAsync`, `DeleteProjectAsync`)
  - list and get users (`ListUsersAsync`, `ListUsersPageAsync`, `GetUserAsync`)
  - activate and deactivate a user in all of their projects (`ActivateUserAsync`, `DeactivateUserAsync`)
  - list the datacenters your subscription can create projects in (`ListDatacentersAsync`)

  Archiving a project deletes all its environments except production, deactivates all languages except the default
  one and revokes pending invitations. Restoring the project brings none of this back.

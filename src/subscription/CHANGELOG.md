# Kontent.Ai.Subscription

All notable changes to this package are documented here.

## Unreleased

### Added

- **Client for the Subscription API.**

  Register it with `services.AddSubscriptionClient(...)` or build it with `SubscriptionClient.Create(...)`. Calls
  return a `SubscriptionResult<T>` instead of throwing. The client can:

  - list and get projects (`ListProjectsAsync`, `ListProjectsPageAsync`, `GetProjectAsync`)
  - list and get users (`ListUsersAsync`, `ListUsersPageAsync`, `GetUserAsync`)
  - list the datacenters your subscription can create projects in (`ListDatacentersAsync`)

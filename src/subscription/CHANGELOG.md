# Kontent.Ai.Subscription

All notable changes to this package are documented here.

## Unreleased

### Added

- **Client for the Subscription API.**

  Register it with `services.AddSubscriptionClient(...)` or build it with `SubscriptionClient.Create(...)`. It lists
  the datacenters your subscription can create projects in (`ListDatacentersAsync`). Calls return a
  `SubscriptionResult<T>` instead of throwing.

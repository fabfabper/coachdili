# ADR-0008: .NET 10 LTS

- **Status**: Accepted
- **Date**: 2026-12-03

## Context
.NET 10 is the current LTS release (supported until Nov 2028). .NET 9 (STS) is out of support.

## Decision
Target `net10.0`; pin the SDK via `/global.json` (`rollForward: latestFeature`). Upgrade to the next LTS (.NET 12) when it is released.

## Consequences
- Developers/agents need the .NET 10 SDK installed.

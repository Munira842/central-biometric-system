# Architecture and implementation decisions

## Network model
Each branch has its own LAN and internet connection. Install one Branch Agent on a small always-on PC/server inside each branch. The agent initiates outbound HTTPS connections to the cloud; no inbound port forwarding to biometric terminals is required.

## Device integration
Implement one adapter per vendor/protocol, not one hard-coded flow per terminal. Each adapter should normalize source records into a common event:
- branch identifier
- device code
- employee code
- UTC event timestamp
- verification method (fingerprint, face, card, PIN, unknown)
- event type (check-in, check-out, or vendor raw event)
- stable vendor event identifier
- raw payload for diagnostics, with sensitive biometric templates excluded

Possible integration methods vary by model/firmware: vendor SDK over LAN, documented HTTP API, push/ADMS callback, or scheduled polling. “Instant” delivery is only possible where the device/protocol supports push; otherwise polling interval determines latency.

## Reliability requirements before production
- Durable local queue (SQLite) in Branch Agent.
- Per-agent credentials and branch-scoped authorization.
- Idempotent ingestion and replay protection.
- TLS validation and secret rotation.
- Device clock/time-zone validation; store timestamps in UTC.
- Monitoring, logs, backups, retention, and alerting.
- Do not transfer/store fingerprint or face templates unless explicitly required and legally approved. Attendance event metadata is normally sufficient.

## Next implementation milestone
Collect exact manufacturer, model, firmware, and LAN integration capability for at least one device in a pilot branch. Implement and test the first adapter, then add vendors incrementally.

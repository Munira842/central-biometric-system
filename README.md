# Central Biometric Attendance – Starter

Starter architecture for one company, multiple branches, independent branch networks, multiple biometric device vendors/models, and a central cloud deployment on Render.

## Included
- `src/CloudApi`: ASP.NET Core 8 minimal API starter with health and attendance-ingestion endpoints.
- `src/BranchAgent`: .NET 8 Worker Service skeleton for polling local devices and forwarding events to the cloud API.
- `db/schema.sql`: PostgreSQL schema for branches, devices, employees, raw device logs, and sync tracking.
- `docs/architecture.md`: deployment and integration notes.

## Important limitations
This is a foundation, not a production-ready attendance product. No vendor SDK/protocol is implemented yet. Real-time ingestion depends on each device's supported push protocol or the vendor connector/polling method. Device compatibility must be validated against exact model and firmware. Configure HTTPS, authentication, secrets, backups, monitoring, and retention before production use.

## Cloud deployment on Render
1. Push this folder to a private Git repository.
2. Create a Render PostgreSQL database.
3. Create a Docker Web Service using `src/CloudApi/Dockerfile` (or set the Dockerfile path accordingly).
4. Set environment variable `DATABASE_URL` or `ConnectionStrings__Default` according to your chosen connection-string convention. This starter currently expects `ConnectionStrings__Default` in standard Npgsql format.
5. Set a strong `INGEST_API_KEY` secret.
6. Apply `db/schema.sql` to the PostgreSQL database.
7. Deploy one BranchAgent instance per branch on a small always-on Windows/Linux machine inside that branch network.

Render services should be private where possible; expose only the HTTPS API endpoint needed by branch agents. Never expose biometric devices directly to the public internet.

## Local API run
```bash
cd src/CloudApi
dotnet run
```

## Branch agent configuration
Set:
- `CLOUD_API_URL`: e.g. `https://your-service.onrender.com`
- `BRANCH_ID`: branch UUID from the database
- `AGENT_API_KEY`: same ingest key for this starter (replace with per-agent credentials before production)

The agent currently contains a placeholder device polling loop. Implement vendor-specific adapters after confirming exact device models and connectivity methods.

## Virtual device simulator (no physical devices required)
The `simulator/` folder contains a synthetic multi-vendor test setup:
- 3 demo branches, 100 demo employees, and 10 virtual devices.
- Vendors/models represented: ZKTeco K40/SpeedFace, Hikvision MinMoe, Anviz FaceDeep, Suprema BioStation.
- Synthetic fingerprint, face, card, and PIN attendance events.
- Optional simulated connectivity outage and retry queue.
- No real fingerprint templates, face images, or biometric data are generated or stored.

### 1) Seed demo records
Run `db/schema.sql` and then `simulator/seed.sql` against your PostgreSQL database.

### 2) Run locally without a cloud API
Requires Python 3.9+; no third-party packages needed:
```bash
cd simulator
python simulator.py --interval 3 --events-per-cycle 5 --simulate-outage
```
This prints generated events and appends them to `simulated-events.jsonl`.

### 3) Send synthetic events to the cloud API
After deploying the API and setting `INGEST_API_KEY`:
```bash
python simulator.py --api-url https://YOUR-SERVICE.onrender.com --api-key YOUR_INGEST_KEY
```

The simulator is a test harness, not a real vendor connector. Actual device integration still requires validating each physical model's SDK, protocol, network access, and firmware.

## Dashboard (included)
The API serves the Arabic dashboard at `/` from `src/CloudApi/wwwroot/index.html`.
Set the following Render environment variables:
- `ConnectionStrings__Default`: PostgreSQL connection string.
- `INGEST_API_KEY`: secret used by branch agents and the simulator to submit device events.
- `ADMIN_API_KEY`: a separate strong secret used to view dashboard data.

The dashboard calls the protected `GET /api/v1/dashboard` endpoint using the `X-Admin-Key` header. The key is held in page memory only and is not saved to browser storage. The page refreshes every 30 seconds.

### Dashboard setup
1. Apply `db/schema.sql` to PostgreSQL.
2. Optionally load demo branches, employees, and devices with `simulator/seed.sql`.
3. Deploy the Cloud API on Render and set the three environment variables above.
4. Open the service URL. Enter `ADMIN_API_KEY` in the dashboard and press **اتصال وتحديث**.
5. Send test events using the simulator with `--api-url` and `--api-key`.

Device online status is based on a device event received within the last five minutes. A device that has never sent an event will appear offline. This starter dashboard is an operational prototype; production use still requires per-agent credentials, role-based admin authentication, audit logs, database migrations, and deployment hardening.

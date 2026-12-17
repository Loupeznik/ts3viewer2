# TS3Viewer2

TS3Viewer2 provides a REST API an a web interface mainly for interacting with self-hosted [TeamSpeak3](https://www.teamspeak.com/en/) servers. Additionally it is able to control an instance of [TS3AudioBot](https://github.com/Splamy/TS3AudioBot). In the future it will also be expanded to offer the ability to fully administer one or multiple servers.

The project is still under development.

## Development

Prerequisities for local development:

- .NET 10 SDK
- Node.js 24+
- TeamSpeak3 Server (local installation or Docker)
- TS3AudioBot (optional)

This project uses and depends on forked version of [TS3QueryApi](https://github.com/nikeee/TeamSpeak3QueryApi) which can be found [here](https://github.com/Loupeznik/TeamSpeak3QueryApi) which was updated to better support concurrent operations on the TeamSpeak3 server query.

The fork is available as a nuget from my NuGet feed at `nuget.dzarsky.eu`. To add the feed to sources, run:

```powershell
dotnet nuget add source https://nuget.dzarsky.eu/v3/index.json --name nuget.dzarsky.eu
```

### Quick Start with Docker Compose

The easiest way to run the full stack (TeamSpeak server, API and web) locally:

```bash
./scripts/e2e-up.sh      # build, start and seed test users
./scripts/e2e-down.sh    # stop (add --purge to also delete the data volumes)
```

On first run the script creates a `.env` file in the repository root with a random ServerQuery password (`TS3_QUERY_TOKEN`) and a new JWT signing key (`SECURITY_JWT_KEY`). Existing values are kept. It then seeds these API users:

| Login | Permissions | Password |
| --- | --- | --- |
| `e2e-admin` | SuperAdmin | `e2e-admin-password` |
| `e2e-moderator` | ClientAdmin | `e2e-moderator-password` |
| `e2e-plain` | none | `e2e-plain-password` |

The `react-app` user gets the `VITE_APP_SECRET` from `src/DZarsky.TS3Viewer2.Web/.env.development`.

Services:
- **TeamSpeak server** (official `teamspeak:3.13.9` image, emulated on ARM) on ports 9987/udp, 10011 and 30033
- **API** on http://localhost:20800 (OpenAPI document at `/openapi/v1.json`, API reference at `/scalar`)
- **Web** on http://localhost:20801

The API container runs as the non-root `app` user (UID 1654). The start script hands data volumes created by older root containers over to it.

#### Generating a JWT signing key

The API signs tokens with RS256. `Security:Jwt:Key` must be a base64 encoded RSA private key in JWK format. The API refuses to start with an invalid key.

```bash
./scripts/generate-jwk.sh
```

#### Query IP Allowlist

The `query_ip_allowlist.txt` file at the repo root is mounted into the TeamSpeak container to allow server query connections from Docker network IPs. The default content (`0.0.0.0/0`) allows all IPs, which is suitable for local development only.

### Testing

See [docs/testing.md](docs/testing.md) for details.

```bash
./scripts/test-backend.sh                          # backend integration tests (runs in the .NET 10 SDK container)

cd src/DZarsky.TS3Viewer2.Web
npm run test:e2e                                   # Playwright against the Vite dev server with a mocked API
npm run test:e2e:real                              # Playwright against the Docker Compose stack (start it first)
```

### Regenerating the API client

The frontend client in `src/DZarsky.TS3Viewer2.Web/src/api` is generated with `@hey-api/openapi-ts` from the running API (Development environment):

```bash
cd src/DZarsky.TS3Viewer2.Web
npm run types:openapi                              # reads http://localhost:20800/openapi/v1.json
OPENAPI_URL=http://localhost:5274/openapi/v1.json npm run types:openapi
```

### Running TeamSpeak3 Server (Without Docker Compose)

For development without Docker Compose, an instance of TeamSpeak3 server is required. The easiest way to run TeamSpeak3 server locally is via Docker:

```bash
docker run -d -p 9987:9987/udp -p 10011:10011 -p 30033:30033 -e TS3SERVER_LICENSE=accept teamspeak
```

Otherwise it is possible to install the server on your system directly by downloading it from the [official downloads page](https://www.teamspeak.com/en/downloads/#server).

Note that for the API to work optimally with the server, your internal IP needs to be listed in the `query_ip_allowlist.txt` file in the server install directory.

The records should be:

```text
127.0.0.1
::1
172.17.0.1
```

The last record is for your docker host IP.

After running the TeamSpeak3 Server for the first time, copy the global server query credentials and fill these into appsettings/secrets.

### Running TS3AudioBot

Optionally, clone and run TS3AudioBot [TS3AudioBot](https://github.com/Splamy/TS3AudioBot) to use the TS3AudioBot integration.

After configuring the Bot, message `!token` to the bot - this will generate a token which will then need to be filled in AudioBot section of the `appsettings.json` file.

## Configuration

Besides the TeamSpeak, AudioBot, Files, Sentry and connection string sections, `appsettings.json` supports:

| Key | Default | Purpose |
| --- | --- | --- |
| `TeamSpeakServer:AdminGroupName` | `Server Admin` | Members of this TeamSpeak group become SuperAdmin when they register |
| `TeamSpeakServer:AssignableGroupIds` | `[]` | Server groups non-SuperAdmins may assign or remove; empty means every regular group except the admin group |
| `Files:MaxTotalSizeMb` | `2048` | Uploads are rejected once the files directory holds this much |
| `Security:EnforceHttps` | `true` | Enables HSTS and HTTPS redirection. Set to `false` when nothing in front of the API terminates TLS |
| `Security:KnownProxies` | `[]` | IP addresses of reverse proxies whose `X-Forwarded-*` headers are trusted (loopback is always trusted) |
| `Security:KnownNetworks` | `[]` | CIDR ranges of trusted reverse proxies, e.g. `172.18.0.0/16` for a Docker ingress. Without a trusted proxy, every client shares the proxy's rate limit |
| `Security:RateLimits:RequestsPerMinute` | `600` | All requests per client IP and minute |
| `Security:RateLimits:AuthPerMinute` | `10` | Logins per client IP and minute |
| `Security:RateLimits:RegistrationPer10Minutes` | `5` | Registration requests per client IP and 10 minutes |
| `Security:RateLimits:UploadPerMinute` | `10` | Uploads per client IP and minute |

### Registration and permissions

- A user registers with their TeamSpeak unique ID. The API sends a one-time code to that connected client as a private message, and the code must be entered to finish registration.
- Members of the `AdminGroupName` group become SuperAdmin. Everybody else starts without permissions until an API user admin grants them.
- API user admins can only grant or revoke permissions they hold themselves. Only a SuperAdmin can grant SuperAdmin, manage SuperAdmins or manage the `react-app` application user.
- Permissions and the active flag are re-read on every request, so changes apply immediately to existing tokens.
- Members of the TeamSpeak admin group can only be kicked or banned, and their API accounts only managed, by a SuperAdmin. If the TeamSpeak server cannot be asked, these operations fail with `502` instead of guessing.
- Five wrong registration codes block registration for that unique ID for an hour.

### Upgrading from earlier versions

- Kicking a client is now `POST /api/v1/server/clients/{id}/kick`. Removing a server group is `DELETE /api/v1/server/clients/{databaseId}/permissions/{serverGroupId}` without a body.
- Failed logins return `401` and no longer say why. Failed operations return proper status codes (`403`, `404`, `409`, `502`) instead of `200` or `400`.
- `FileDto` no longer contains the absolute server path.
- Self-registration requires the verification code (`POST /api/v1/users/registration/code` first).
- The OpenAPI document moved from Swashbuckle (`/swagger/v1/swagger.json`) to `/openapi/v1.json` and is only served in the Development environment.
- Uploads accept `.mp3`, `.m4a`, `.ogg`, `.oga`, `.opus`, `.wav` and `.flac` files up to 30 MB, at most 10 per request.
- The AudioBot only plays `http(s)` links and plain file names of uploaded songs.
- The API Docker image runs as a non-root user and stores the database and files under `/app/data`. Existing volumes need `chown -R 1654:1654`.

## Hosting

Server requirements:

- A web server with reverse proxy support (NGINX, Apache2/httpd, ...)
- .NET 10 Runtime (see [.NET documentation](https://learn.microsoft.com/en-us/dotnet/core/install/))
- TeamSpeak3 server (see *Running TeamSpeak3 Server* section above)
- TS3AudioBot and its dependencies (optional - see [documentation](https://github.com/Splamy/TS3AudioBot))

Steps:

1. Install and configure TeamSpeak3 server on the target server
2. Build the API in release configuration
3. Build the React app
4. Copy the artifacts to the target server (or use CI/CD to deploy automatically)
5. Copy the files to their own directories (e.g. `/opt/ts3viewer2/web` and `/opt/ts3viewer2/api`)
6. Create a service for the API to run in the background
7. Update appsettings with configuration of your server (e.g. serverquery credentials, path to AudioBot files, etc.)
8. Setup the web server for the React app and API (see *Example NGINX configuration*)
9. Start the service (see *Example service configuration*)

### Web container

The web image (`src/DZarsky.TS3Viewer2.Web/Dockerfile`) serves the build with an unprivileged nginx on port 8080 and sends a Content Security Policy. Set `CSP_CONNECT_SRC` to every origin the browser must call, for example `CSP_CONNECT_SRC="https://api.ts3viewer.yourdomain.com https://o0.ingest.sentry.io"` when Sentry is enabled.

### Example NGINX configuration (Linux)

API

```text
# /etc/nginx/sites-available/ts3viewer2-api
server {
        server_name api.ts3viewer.yourdomain.com;

        client_max_body_size 300m;

        location / {
                proxy_pass http://127.0.0.1:5000;
                proxy_set_header Host $host;
                proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
                proxy_set_header X-Forwarded-Proto $scheme;
        }

        listen 80;
        listen [::]:80;
}
```

WEB (includes PWA configuration)

```text
# /etc/nginx/sites-available/ts3viewer2-web
server {
        include mime.types;

        root /opt/ts3viewer2/web;
        index index.html index.htm;

        server_name web.ts3viewer.yourdomain.com;

        types {
                application/manifest+json  webmanifest;
        }

        location / {
                autoindex off;
                expires off;
                add_header Cache-Control "public, max-age=0, s-maxage=0, must-revalidate" always;
                try_files $uri /index.html;
        }

        location ^~ /assets/ {
                add_header Cache-Control "public, max-age=31536000, s-maxage=31536000, immutable";
                try_files $uri =404;
        }

        location ^~ /workbox- {
                add_header Cache-Control "public, max-age=31536000, s-maxage=31536000, immutable";
                try_files $uri =404;
        }

        listen 80;
        listen [::]:80;
}
```

Run

```bash
ln -s /etc/nginx/sites-available/ts3viewer2-api /etc/nginx/sites-enabled/ts3viewer2-api
ln -s /etc/nginx/sites-available/ts3viewer2-web /etc/nginx/sites-enabled/ts3viewer2-web
```

Depending on how you use the API, you might not want to expose it to the internet. In that case, do not enable the API site configuration.

### Example service configuration

```text
[Unit]
Description=TS3Viewer2 API
[Service]
WorkingDirectory=/opt/ts3viewer2/api
ExecStart=/usr/bin/dotnet /opt/ts3viewer2/api/DZarsky.TS3Viewer2.Api.dll
Restart=always
RestartSec=10
SyslogIdentifier=ts3viewer2-api
User=teamspeak
Environment=ASPNETCORE_ENVIRONMENT=Production
[Install]
WantedBy=multi-user.target
```

Run `sudo service ts3viewer2 start`

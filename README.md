# Eingeraucht 🌿

Karte der Cannabis-Konsumverbotszonen in Deutschland (à la Bubatzkarte), kombiniert mit einer persönlichen
Sammlung „eingerauchter" Orte in Deutschland und Europa. Einrauchen geht auf zwei Wegen:

- **📍 Hier einrauchen:** über den aktuellen Standort (Browser-Geolocation)
- **✍️ Manuell:** nur durch Eingabe von GPS-Koordinaten. Unterstützte Formate sind z. B. `49.41094, 8.70607`,
  `49,41094 8,70607` und `49°24'39.4"N 8°42'21.9"E`. Nur bei manuellen Einträgen lassen sich die Koordinaten
  später korrigieren.

In beiden Fällen ermittelt der Server den Ort aus den Koordinaten:

1. **Deutschland:** per Punkt-in-Polygon die Gemeinde (BKG VG250, Stand 01.01.2026). Hat sie Stadtrecht, ist es
   eine **Stadt** (2.057 Stück, sie zählen für „X von 2.057 Städten“), sonst eine **Gemeinde** (Fallback für Dörfer).
2. **Rest von Europa:** der nächstgelegene benannte Ort aus GeoNames (`cities500`, ca. 88.000 Orte ab
   500 Einwohnern). Der Abstand wird nach Ortsgröße gewichtet, damit z. B. am Eiffelturm Paris gewinnt und nicht
   ein Vorort. Liegt im Umkreis von 30 km nichts (z. B. auf See), wird der Pin abgelehnt.

Die Pinnadel sitzt genau an der gemeldeten Position. Die Listenansicht zeigt alle Pins mit Suche, Sortierung und
Filter nach Bundesland bzw. Land. Im Kartenmodus **„Alle“** erscheinen zusätzlich die Pins der anderen Nutzer in
Grau, mit Nutzername und Datum. Notizen bleiben privat.

**🍺 Hier lecker Bierchen:** Parallel zum Einrauchen gibt es Bier-Pins mit eigenem Reiter, eigener Karte
(bernsteinfarbene Krug-Pins), eigener Städteübersicht und eigenem Fortschritt („X von 2.057 Städten
angestoßen“). Alles andere funktioniert genauso: GPS oder manuell, mehrfache Besuche, **Mittrinker**,
Pins der anderen. Der Reiter **„Beide“** zeigt Rauch- und Bier-Pins zusammen auf einer Karte. Verbotszonen
gibt es nur beim Einrauchen und auf der kombinierten Karte.

Orte lassen sich beliebig oft einrauchen, jeder Besuch ist ein eigener Pin. Beim Einrauchen oder Bearbeiten
kann der Ersteller **Mitraucher** auswählen: Der Pin erscheint dann auch bei ihnen (mit „von …“) und zählt für
ihren Fortschritt. Mitraucher können den Pin nicht bearbeiten, sich aber selbst wieder austragen.

- **Verbotszonen:** live aus OpenStreetMap (Overpass-API) ab Zoomstufe 15. Gezeigt werden 100 m um Schulen, Kitas,
  Spielplätze und Sportstätten sowie Fußgängerzonen (7–20 Uhr)
- **Nutzer:** kein Self-Signup, Nutzer werden nur über das Konsolen-Tool angelegt
- **Stack:** .NET 10 Minimal API, EF Core und SQLite, React, Vite und Leaflet

## Betrieb mit Docker / Podman

Für Podman sind die Befehle identisch, einfach `docker` durch `podman` ersetzen.

```sh
docker compose up -d --build                         # App auf http://localhost:8080
docker exec -it eingeraucht eingeraucht user add tobias
```

Ohne Compose:

```sh
podman build -t eingeraucht .
podman volume create eingeraucht-data
podman run -d --name eingeraucht -p 8080:8080 -v eingeraucht-data:/data \
  --security-opt no-new-privileges --cap-drop ALL --read-only --tmpfs /tmp eingeraucht
podman exec -it eingeraucht eingeraucht user add tobias
```

Der Container ist abgesichert: Die App läuft als unprivilegierter Nutzer `app` (UID 1654, nicht root), kann keine
weiteren Rechte erlangen, hat keine Linux-Capabilities, und beschreibbar sind nur `/data` (Volume) und `/tmp`.

### HTTPS (nötig für den Standort auf dem Handy)

Browser geben den Standort nur über HTTPS (oder `localhost`) heraus. Compose bringt dafür optional Caddy mit:

```sh
# Mit eigener Domain (DNS zeigt auf den Server, Ports 80/443 offen): automatisches Let's-Encrypt-Zertifikat
SITE_ADDRESS=eingeraucht.example.de docker compose --profile https up -d --build

# Im LAN über die IP: Caddy nutzt eine interne CA, am Handy die Zertifikatswarnung einmal bestätigen
SITE_ADDRESS=192.168.1.20 docker compose --profile https up -d --build
```

Rootless Podman darf standardmäßig keine Ports unter 1024 öffnen. Entweder andere Ports wählen
(`HTTPS_PORT=8443 HTTPS_HTTP_PORT=8081 ...`) oder `sysctl net.ipv4.ip_unprivileged_port_start=80` setzen.

Hinter dem Proxy sollte Port 8080 nicht öffentlich erreichbar sein (`HTTP_PORT=127.0.0.1:8080`), da die App
`X-Forwarded-*`-Header vertraut.

### Als App aufs Handy

Eingeraucht ist eine installierbare Web-App mit Manifest, Icons und Vollbildmodus. Voraussetzung ist HTTPS.

- **iPhone:** in **Safari** die Adresse öffnen → Teilen-Symbol → **„Zum Home-Bildschirm“**. Die App startet dann
  mit eigenem Icon im Vollbild. Anmelden muss man sich darin einmal separat, weil iOS Home-Bildschirm-Apps
  getrennt von Safari speichert.
- **Android:** in Chrome Menü → **„App installieren“** bzw. „Zum Startbildschirm hinzufügen“.

Updates kommen automatisch: `index.html` und das Manifest werden bei jedem Start neu geprüft, die übrigen
Dateien haben versionierte Namen.

### Daten & Backup

Alles Persistente liegt im Volume `/data`:

| Pfad | Inhalt |
|---|---|
| `/data/eingeraucht.db` | SQLite-Datenbank (Nutzer, Pins, Orte) |
| `/data/keys/` | Schlüssel für Login-Cookies (ohne sie sind nach einem Neustart alle abgemeldet) |

Backup: `docker exec eingeraucht sh -c 'cp /data/eingeraucht.db /data/backup.db'` und die Datei anschließend mit
`docker cp eingeraucht:/data/backup.db .` herauskopieren.

## Konsolen-Tool

Im Container als `eingeraucht`, lokal per `dotnet run --project src/Eingeraucht.Cli --`:

```
eingeraucht user add <name>          # Passwort wird verdeckt abgefragt (min. 8 Zeichen)
eingeraucht user passwd <name>       # meldet bestehende Sitzungen ab
eingeraucht user list
eingeraucht user delete <name> [-y]
eingeraucht locations stats
eingeraucht germany import <DE_VG250.gpkg | de-gemeinden.seed.json.gz>
eingeraucht europe import <europe-orte.seed.json.gz>
eingeraucht germany export-seed <DE_VG250.gpkg> <ziel.seed.json.gz>
eingeraucht europe export-seed <cities500.zip> <admin1CodesASCII.txt> <ziel.seed.json.gz>
```

Ohne TTY lässt sich das Passwort per stdin übergeben: `echo 'geheim123' | docker exec -i eingeraucht eingeraucht user add anna`.

## Ortsdaten aktualisieren

Zwei Seeds sind eingecheckt und werden ins Image gebaut: `data/de-gemeinden.seed.json.gz` (VG250, 6,4 MB) und
`data/europe-orte.seed.json.gz` (GeoNames, 1,9 MB). Beim Start importiert die App einen Seed, wenn er neuer ist
als der Stand in der Datenbank. Der erste Start dauert dadurch einmalig gut 10 Sekunden.

- **Deutschland (neuer VG250-Jahrgang):** [VG250 (GeoPackage, Ebenen, UTM32s)](https://gdz.bkg.bund.de/index.php/default/verwaltungsgebiete-1-250-000-ebenen-stand-01-01-vg250-ebenen-01-01.html)
  herunterladen, entpacken und `dotnet run --project src/Eingeraucht.Cli -- germany export-seed DE_VG250.gpkg data/de-gemeinden.seed.json.gz`
- **Europa:** [cities500.zip und admin1CodesASCII.txt](https://download.geonames.org/export/dump/) herunterladen und
  `dotnet run --project src/Eingeraucht.Cli -- europe export-seed cities500.zip admin1CodesASCII.txt data/europe-orte.seed.json.gz`

Danach das Image neu bauen. Alternativ die Seed-Datei löschen, dann lädt der Docker-Build die Rohdaten selbst
herunter (`--build-arg VG250_URL=...` / `GEONAMES_URL=...`). Orte, die wegfallen (z. B. durch Gemeindefusionen),
bleiben für bestehende Pins erhalten und werden nur deaktiviert.

## Lokale Entwicklung

Voraussetzungen: .NET 10 SDK und Node.js 22 oder neuer. Alle Befehle laufen im Repo-Root.

```sh
dotnet run --project src/Eingeraucht.Cli -- user add dev     # legt data/eingeraucht.db an
dotnet run --project src/Eingeraucht.Api                     # API auf http://localhost:5024
cd web && npm install && npm run dev                         # Frontend auf http://localhost:5173 (Proxy /api → 5024)
dotnet test
```

Den Standort zum Testen setzt man in den Chrome DevTools unter *More tools → Sensors → Location*.

Schema-Änderungen:
`dotnet ef migrations add <Name> --project src/Eingeraucht.Core --startup-project src/Eingeraucht.Api --output-dir Data/Migrations`

## Hinweise

- Die Verbotszonen gibt es nur in Deutschland, denn das KCanG gilt nur hier. Sie sind eine Vereinfachung: KCanG §5 spricht von „Sichtweite", angenommen werden 100 m.
  Grundlage sind OSM-Daten, alle Angaben sind ohne Gewähr.
- Die Verbotszonen-Daten holt das **Backend** von den öffentlichen Overpass-Servern, nicht der Browser. Es cacht
  sie pro Kartenkachel (ca. 2 km) ein halbes Jahr lang in SQLite, für alle Nutzer gemeinsam. Es läuft immer nur eine
  Overpass-Abfrage gleichzeitig, ein überlasteter Server (429/5xx/Timeout) wird 5 Minuten pausiert, und bei
  Ausfall werden ältere Cache-Daten ausgeliefert. Das Overlay erscheint erst ab Zoom 15.
- Die öffentlichen Overpass-Server sind zeitweise komplett überlastet. Mit einer eigenen Instanz (oder anderen
  Servern) lassen sich die URLs per Umgebungsvariable überschreiben, z. B.
  `Eingeraucht__OverpassUrls__0=https://overpass.example.org/api/interpreter` (weitere mit `__1`, `__2`, …).
- GeoNames nennt große Städte teils englisch („Vienna“, „Athens“), Regionen ebenfalls („Balearic Islands“).
- Quellen: © OpenStreetMap-Mitwirkende (ODbL) · © GeoBasis-DE / BKG (2026), dl-de/by-2-0 (VG250) · GeoNames (CC BY 4.0)

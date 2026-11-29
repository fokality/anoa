namespace Anoa.Core.Storage;

/// <summary>SQLite schema. Times are UTC Unix milliseconds. Bump <see cref="Version"/> and add a migration step for changes.</summary>
internal static class Schema
{
    public const int Version = 4;

    public const string V1 = """
        CREATE TABLE IF NOT EXISTS schema_version (version INTEGER NOT NULL);

        CREATE TABLE IF NOT EXISTS setting (
            key   TEXT PRIMARY KEY,
            value TEXT NOT NULL
        );

        -- One row per collection run.
        CREATE TABLE IF NOT EXISTS poll (
            id          INTEGER PRIMARY KEY,
            started_at  INTEGER NOT NULL,
            finished_at INTEGER,
            mode        TEXT NOT NULL,
            jobs        TEXT NOT NULL,
            outcome     TEXT NOT NULL,
            error       TEXT
        );
        CREATE INDEX IF NOT EXISTS ix_poll_started ON poll (started_at);

        -- Every device ever seen, keyed by MAC.
        CREATE TABLE IF NOT EXISTS device (
            mac        TEXT PRIMARY KEY,
            first_seen INTEGER NOT NULL,
            last_seen  INTEGER NOT NULL,
            name       TEXT,
            address    TEXT,
            nickname   TEXT
        );

        -- A client seen online in a poll. Absence in a poll that collected clients means offline.
        CREATE TABLE IF NOT EXISTS client_sample (
            poll_id   INTEGER NOT NULL REFERENCES poll (id),
            ts        INTEGER NOT NULL,
            mac       TEXT NOT NULL,
            name      TEXT,
            address   TEXT,
            band      TEXT NOT NULL,
            signal    INTEGER,
            phy_rate  INTEGER,
            node_id   TEXT,
            extra     TEXT
        );
        CREATE INDEX IF NOT EXISTS ix_client_sample_ts ON client_sample (ts);
        CREATE INDEX IF NOT EXISTS ix_client_sample_mac_ts ON client_sample (mac, ts);

        CREATE TABLE IF NOT EXISTS mesh_node_sample (
            poll_id   INTEGER NOT NULL REFERENCES poll (id),
            ts        INTEGER NOT NULL,
            node_id   TEXT NOT NULL,
            name      TEXT,
            mac       TEXT,
            address   TEXT,
            role      TEXT NOT NULL,
            parent_id TEXT,
            backhaul  TEXT NOT NULL,
            extra     TEXT
        );
        CREATE INDEX IF NOT EXISTS ix_mesh_node_sample_ts ON mesh_node_sample (ts);

        -- Cumulative counters as the router reports them; deltas are computed when reading.
        CREATE TABLE IF NOT EXISTS counter_sample (
            poll_id    INTEGER NOT NULL REFERENCES poll (id),
            ts         INTEGER NOT NULL,
            interface  TEXT NOT NULL,
            band       TEXT NOT NULL,
            tx_packets INTEGER, tx_errors INTEGER, rx_packets INTEGER, rx_errors INTEGER,
            tx_bytes   INTEGER, rx_bytes INTEGER
        );
        CREATE INDEX IF NOT EXISTS ix_counter_sample_if_ts ON counter_sample (interface, ts);

        -- Status, identity and config are stored when they change. last_seen moves while unchanged.
        CREATE TABLE IF NOT EXISTS snapshot (
            id         INTEGER PRIMARY KEY,
            kind       TEXT NOT NULL,
            first_seen INTEGER NOT NULL,
            last_seen  INTEGER NOT NULL,
            hash       TEXT NOT NULL,
            json       TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS ix_snapshot_kind ON snapshot (kind, first_seen);

        CREATE TABLE IF NOT EXISTS log_entry (
            id       INTEGER PRIMARY KEY,
            ts       INTEGER NOT NULL,
            category TEXT NOT NULL,
            severity TEXT NOT NULL,
            message  TEXT NOT NULL,
            seq      INTEGER NOT NULL,
            UNIQUE (ts, category, message, seq)
        );
        CREATE INDEX IF NOT EXISTS ix_log_entry_ts ON log_entry (ts);
        """;

    /// <summary>Rollups of the noisy series. resolution is 'hour' or 'day'; bucket is the UTC start of the hour or day.</summary>
    public const string V2 = """
        CREATE TABLE IF NOT EXISTS client_rollup (
            resolution TEXT NOT NULL,
            bucket     INTEGER NOT NULL,
            mac        TEXT NOT NULL,
            samples    INTEGER NOT NULL,
            signal_avg REAL,
            signal_min INTEGER,
            signal_max INTEGER,
            band       TEXT NOT NULL,
            node_id    TEXT,
            address    TEXT,
            PRIMARY KEY (resolution, bucket, mac)
        );
        CREATE INDEX IF NOT EXISTS ix_client_rollup_mac ON client_rollup (mac, bucket);

        -- Polls per bucket; client_polls counts the polls that collected clients (to tell offline from not polled).
        CREATE TABLE IF NOT EXISTS poll_rollup (
            resolution   TEXT NOT NULL,
            bucket       INTEGER NOT NULL,
            polls        INTEGER NOT NULL,
            failed       INTEGER NOT NULL,
            client_polls INTEGER NOT NULL,
            PRIMARY KEY (resolution, bucket)
        );

        -- Last cumulative counter values in each bucket.
        CREATE TABLE IF NOT EXISTS counter_rollup (
            resolution TEXT NOT NULL,
            bucket     INTEGER NOT NULL,
            interface  TEXT NOT NULL,
            band       TEXT NOT NULL,
            samples    INTEGER NOT NULL,
            tx_packets INTEGER, tx_errors INTEGER, rx_packets INTEGER, rx_errors INTEGER,
            tx_bytes   INTEGER, rx_bytes INTEGER,
            PRIMARY KEY (resolution, bucket, interface)
        );

        -- Last mesh layout seen in each bucket.
        CREATE TABLE IF NOT EXISTS mesh_node_rollup (
            resolution TEXT NOT NULL,
            bucket     INTEGER NOT NULL,
            node_id    TEXT NOT NULL,
            samples    INTEGER NOT NULL,
            name       TEXT,
            mac        TEXT,
            address    TEXT,
            role       TEXT NOT NULL,
            parent_id  TEXT,
            backhaul   TEXT NOT NULL,
            PRIMARY KEY (resolution, bucket, node_id)
        );
        """;

    /// <summary>Names and locations the user gives the routers in the mesh. key is the unit's MAC, or "id:" + node id when it has none.</summary>
    public const string V3 = """
        CREATE TABLE IF NOT EXISTS mesh_unit (
            key        TEXT PRIMARY KEY,
            name       TEXT,
            location   TEXT,
            updated_at INTEGER NOT NULL
        );
        """;

    /// <summary>
    /// Several routers are polled: logs and counters record which one they came from. unit is the unit's MAC for a
    /// satellite and '' for the main router (the one ROUTER_URL points to). Runs once, when upgrading to version 4.
    /// </summary>
    public const string V4 = """
        CREATE TABLE log_entry_v4 (
            id       INTEGER PRIMARY KEY,
            ts       INTEGER NOT NULL,
            category TEXT NOT NULL,
            severity TEXT NOT NULL,
            message  TEXT NOT NULL,
            seq      INTEGER NOT NULL,
            unit     TEXT NOT NULL DEFAULT '',
            UNIQUE (unit, ts, category, message, seq)
        );
        INSERT INTO log_entry_v4 (id, ts, category, severity, message, seq) SELECT id, ts, category, severity, message, seq FROM log_entry;
        DROP TABLE log_entry;
        ALTER TABLE log_entry_v4 RENAME TO log_entry;
        CREATE INDEX IF NOT EXISTS ix_log_entry_ts ON log_entry (ts);

        ALTER TABLE counter_sample ADD COLUMN unit TEXT NOT NULL DEFAULT '';
        CREATE INDEX IF NOT EXISTS ix_counter_sample_unit_ts ON counter_sample (unit, ts);

        CREATE TABLE counter_rollup_v4 (
            resolution TEXT NOT NULL,
            bucket     INTEGER NOT NULL,
            unit       TEXT NOT NULL DEFAULT '',
            interface  TEXT NOT NULL,
            band       TEXT NOT NULL,
            samples    INTEGER NOT NULL,
            tx_packets INTEGER, tx_errors INTEGER, rx_packets INTEGER, rx_errors INTEGER,
            tx_bytes   INTEGER, rx_bytes INTEGER,
            PRIMARY KEY (resolution, bucket, unit, interface)
        );
        INSERT INTO counter_rollup_v4 (resolution, bucket, interface, band, samples, tx_packets, tx_errors, rx_packets, rx_errors, tx_bytes, rx_bytes)
            SELECT resolution, bucket, interface, band, samples, tx_packets, tx_errors, rx_packets, rx_errors, tx_bytes, rx_bytes FROM counter_rollup;
        DROP TABLE counter_rollup;
        ALTER TABLE counter_rollup_v4 RENAME TO counter_rollup;
        """;
}

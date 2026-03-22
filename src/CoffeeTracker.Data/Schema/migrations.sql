-- Migration: 001_initial_schema
CREATE TABLE IF NOT EXISTS Roasters (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL,
    Slug TEXT NOT NULL UNIQUE,
    Domain TEXT NOT NULL,
    AdapterType TEXT NOT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS Products (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    RoasterId INTEGER NOT NULL REFERENCES Roasters(Id),
    ExternalId TEXT NOT NULL,
    Name TEXT NOT NULL,
    ProductUrl TEXT,
    IsAvailable INTEGER NOT NULL DEFAULT 1,
    FirstSeenAt TEXT NOT NULL DEFAULT (datetime('now')),
    LastSeenAt TEXT NOT NULL DEFAULT (datetime('now')),
    UNIQUE(RoasterId, ExternalId)
);

CREATE TABLE IF NOT EXISTS PriceSnapshots (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ProductId INTEGER NOT NULL REFERENCES Products(Id),
    PriceCAD REAL NOT NULL,
    WeightGrams REAL NOT NULL,
    PricePer100g REAL NOT NULL,
    VariantInfo TEXT,
    FetchedAt TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS FetchRuns (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    StartedAt TEXT NOT NULL,
    CompletedAt TEXT,
    TotalSources INTEGER NOT NULL DEFAULT 0,
    SuccessCount INTEGER NOT NULL DEFAULT 0,
    FailureCount INTEGER NOT NULL DEFAULT 0,
    ErrorDetails TEXT
);

CREATE INDEX IF NOT EXISTS idx_products_roaster ON Products(RoasterId);
CREATE INDEX IF NOT EXISTS idx_snapshots_product ON PriceSnapshots(ProductId);
CREATE INDEX IF NOT EXISTS idx_snapshots_fetched ON PriceSnapshots(FetchedAt);
CREATE INDEX IF NOT EXISTS idx_products_external ON Products(RoasterId, ExternalId);

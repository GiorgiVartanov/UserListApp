CREATE TABLE IF NOT EXISTS users (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name text NOT NULL CHECK (length(btrim(name)) BETWEEN 1 AND 100),
    email text NOT NULL CHECK (length(btrim(email)) BETWEEN 1 AND 254),
    password_hash text NOT NULL,
    last_login timestamptz,
    blocked boolean NOT NULL DEFAULT false,
    verified boolean NOT NULL DEFAULT false
);

CREATE UNIQUE INDEX IF NOT EXISTS users_email_unique ON users (lower(btrim(email)));
CREATE INDEX IF NOT EXISTS users_login_order ON users (last_login DESC NULLS LAST, id DESC);

CREATE TABLE IF NOT EXISTS app_seeds (
    name text PRIMARY KEY
);

CREATE TABLE IF NOT EXISTS user_list_keys (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    xml text NOT NULL
);

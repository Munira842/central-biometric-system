CREATE EXTENSION IF NOT EXISTS pgcrypto;

CREATE TABLE IF NOT EXISTS branches (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  code varchar(50) NOT NULL UNIQUE,
  name varchar(200) NOT NULL,
  is_active boolean NOT NULL DEFAULT true,
  created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE IF NOT EXISTS employees (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  employee_code varchar(100) NOT NULL UNIQUE,
  full_name varchar(250) NOT NULL,
  branch_id uuid REFERENCES branches(id),
  is_active boolean NOT NULL DEFAULT true,
  created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE IF NOT EXISTS devices (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  branch_id uuid NOT NULL REFERENCES branches(id),
  device_code varchar(100) NOT NULL,
  vendor varchar(100) NOT NULL,
  model varchar(150),
  firmware_version varchar(100),
  integration_type varchar(50),
  local_address varchar(255),
  is_active boolean NOT NULL DEFAULT true,
  last_seen_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  UNIQUE(branch_id, device_code)
);

CREATE TABLE IF NOT EXISTS device_logs (
  id bigserial PRIMARY KEY,
  branch_id uuid NOT NULL REFERENCES branches(id),
  device_code varchar(100) NOT NULL,
  employee_code varchar(100) NOT NULL,
  event_time_utc timestamptz NOT NULL,
  verification_method varchar(50) NOT NULL,
  event_type varchar(50) NOT NULL,
  vendor_event_id varchar(200) NOT NULL,
  raw_payload jsonb NOT NULL DEFAULT '{}'::jsonb,
  received_at timestamptz NOT NULL DEFAULT now(),
  UNIQUE(branch_id, device_code, vendor_event_id)
);
CREATE INDEX IF NOT EXISTS ix_device_logs_employee_time ON device_logs(employee_code, event_time_utc DESC);
CREATE INDEX IF NOT EXISTS ix_device_logs_branch_time ON device_logs(branch_id, event_time_utc DESC);

CREATE TABLE IF NOT EXISTS sync_history (
  id bigserial PRIMARY KEY,
  branch_id uuid NOT NULL REFERENCES branches(id),
  device_code varchar(100),
  started_at timestamptz NOT NULL DEFAULT now(),
  completed_at timestamptz,
  status varchar(30) NOT NULL,
  records_received integer NOT NULL DEFAULT 0,
  error_message text
);

-- Demo data: one company, 3 branches, 100 employees, 10 virtual devices.
-- Run db/schema.sql first, then this file. Safe to run more than once.
INSERT INTO branches (id, code, name) VALUES
('10000000-0000-4000-8000-000000000001','BR-RUH','فرع الرياض'),
('10000000-0000-4000-8000-000000000002','BR-JED','فرع جدة'),
('10000000-0000-4000-8000-000000000003','BR-DMM','فرع الدمام')
ON CONFLICT (code) DO NOTHING;

INSERT INTO employees (employee_code, full_name, branch_id)
SELECT 'EMP-' || lpad(n::text, 3, '0'), 'موظف تجريبي ' || lpad(n::text, 3, '0'),
       CASE WHEN n <= 34 THEN '10000000-0000-4000-8000-000000000001'::uuid
            WHEN n <= 67 THEN '10000000-0000-4000-8000-000000000002'::uuid
            ELSE '10000000-0000-4000-8000-000000000003'::uuid END
FROM generate_series(1,100) AS n
ON CONFLICT (employee_code) DO NOTHING;

INSERT INTO devices (branch_id, device_code, vendor, model, firmware_version, integration_type)
VALUES
('10000000-0000-4000-8000-000000000001','RUH-ZK-01','ZKTeco','K40','SIM-1.0','simulator'),
('10000000-0000-4000-8000-000000000001','RUH-ZK-02','ZKTeco','SpeedFace','SIM-1.0','simulator'),
('10000000-0000-4000-8000-000000000001','RUH-HK-01','Hikvision','MinMoe','SIM-1.0','simulator'),
('10000000-0000-4000-8000-000000000001','RUH-SP-01','Suprema','BioStation','SIM-1.0','simulator'),
('10000000-0000-4000-8000-000000000002','JED-ZK-01','ZKTeco','K40','SIM-1.0','simulator'),
('10000000-0000-4000-8000-000000000002','JED-AN-01','Anviz','FaceDeep','SIM-1.0','simulator'),
('10000000-0000-4000-8000-000000000002','JED-HK-01','Hikvision','MinMoe','SIM-1.0','simulator'),
('10000000-0000-4000-8000-000000000003','DMM-ZK-01','ZKTeco','SpeedFace','SIM-1.0','simulator'),
('10000000-0000-4000-8000-000000000003','DMM-SP-01','Suprema','BioStation','SIM-1.0','simulator'),
('10000000-0000-4000-8000-000000000003','DMM-AN-01','Anviz','FaceDeep','SIM-1.0','simulator')
ON CONFLICT (branch_id, device_code) DO NOTHING;

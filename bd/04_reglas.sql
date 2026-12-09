-- =====================================================================
-- Reglas del negocio de la app (Actividad 03) - ejecutar DESPUÉS de 03_usuarios.sql
-- 1) Agrega el concepto DEVOLUCION_PAGO: lo pagado que se le devuelve al cliente
--    cuando se cancela una reserva y no se llevó el vestido.
-- 2) Deja coherentes los datos de prueba con las reglas de la app:
--    - todas las fechas de alquileres, pagos y devoluciones quedan en el pasado
--      (antes estaban hasta el 23/12/2026 aunque figuraban como terminados);
--    - los vestidos se compraron antes del primer alquiler;
--    - cada alquiler terminado tiene cobrado el alquiler y la garantía, y la garantía
--      se devolvió descontando las multas. El N.º 20 queda a propósito CON DEUDA
--      para mostrar cómo se ve una cuenta pendiente.
-- Se puede ejecutar una sola vez sobre los datos de 02_datos.sql.
-- =====================================================================
SET client_encoding = 'UTF8';
SET search_path TO tienda, public;
BEGIN;

-- 1) Nuevo concepto de pago
ALTER TABLE pago DROP CONSTRAINT IF EXISTS pago_concepto_check;
ALTER TABLE pago ADD CONSTRAINT pago_concepto_check
    CHECK (concepto IN ('ANTICIPO','ALQUILER','GARANTIA','MULTA','DEVOLUCION_GARANTIA','DEVOLUCION_PAGO'));

-- 2a) Fechas en el pasado: los alquileres corren 16 días antes; los arreglos viejos, 30 días antes.
UPDATE alquiler         SET fecha_registro   = fecha_registro   - INTERVAL '16 days';
UPDATE detalle_alquiler SET fecha_inicio     = fecha_inicio     - 16, fecha_fin = fecha_fin - 16;
UPDATE pago             SET fecha_pago       = fecha_pago       - INTERVAL '16 days';
UPDATE devolucion       SET fecha_devolucion = fecha_devolucion - 16;
UPDATE mantenimiento    SET fecha_inicio = fecha_inicio - 30, fecha_fin = fecha_fin - 30 WHERE id_mantenimiento <= 16;
UPDATE mantenimiento    SET fecha_inicio = DATE '2026-12-08' WHERE id_mantenimiento = 19;                 -- arreglo en curso
UPDATE mantenimiento    SET fecha_inicio = DATE '2026-11-25', fecha_fin = DATE '2026-11-27' WHERE id_mantenimiento = 20;
UPDATE vestido          SET fecha_adquisicion = DATE '2026-09-01';

-- 2b) Cuentas de los alquileres terminados (menos el N.º 20, que queda con deuda).
DO $$
DECLARE
    a RECORD;
    usado NUMERIC(10,2);
BEGIN
    FOR a IN
        SELECT al.id_alquiler,
               MIN(d.fecha_inicio) AS inicio,
               MAX(dv.fecha_devolucion) AS vuelta,
               SUM(d.subtotal) AS total,
               SUM(d.garantia) AS garantia,
               COALESCE(SUM(dv.total_multa), 0) AS multas,
               COALESCE((SELECT SUM(monto) FROM pago p WHERE p.id_alquiler = al.id_alquiler AND concepto IN ('ANTICIPO','ALQUILER')), 0) AS pagado,
               COALESCE((SELECT SUM(monto) FROM pago p WHERE p.id_alquiler = al.id_alquiler AND concepto = 'GARANTIA'), 0) AS gar_cobrada,
               COALESCE((SELECT SUM(monto) FROM pago p WHERE p.id_alquiler = al.id_alquiler AND concepto = 'DEVOLUCION_GARANTIA'), 0) AS gar_devuelta,
               (SELECT metodo_pago FROM pago p WHERE p.id_alquiler = al.id_alquiler ORDER BY id_pago LIMIT 1) AS metodo
        FROM alquiler al
        JOIN detalle_alquiler d ON d.id_alquiler = al.id_alquiler
        LEFT JOIN devolucion dv ON dv.id_detalle = d.id_detalle
        WHERE al.estado = 'FINALIZADO' AND al.id_alquiler <> 20
        GROUP BY al.id_alquiler
        ORDER BY al.id_alquiler
    LOOP
        -- el resto del alquiler, el día que se lo llevó
        IF a.total > a.pagado THEN
            INSERT INTO pago (id_alquiler, fecha_pago, monto, metodo_pago, concepto, referencia)
            VALUES (a.id_alquiler, a.inicio + TIME '10:00', a.total - a.pagado, COALESCE(a.metodo, 'EFECTIVO'), 'ALQUILER',
                    CASE WHEN COALESCE(a.metodo, 'EFECTIVO') = 'EFECTIVO' THEN NULL ELSE 'TX-' || a.id_alquiler || '-2' END);
        END IF;
        -- la garantía que faltaba, al entregar
        IF a.garantia > a.gar_cobrada THEN
            INSERT INTO pago (id_alquiler, fecha_pago, monto, metodo_pago, concepto)
            VALUES (a.id_alquiler, a.inicio + TIME '10:05', a.garantia - a.gar_cobrada, 'EFECTIVO', 'GARANTIA');
        END IF;
        -- al volver: las multas se pagan con la garantía y el resto se devuelve
        --  (si la multa es mayor que la garantía que queda, la diferencia se paga en efectivo)
        usado := LEAST(a.multas, a.garantia - a.gar_devuelta);
        IF usado > 0 THEN
            INSERT INTO pago (id_alquiler, fecha_pago, monto, metodo_pago, concepto, referencia) VALUES
                (a.id_alquiler, a.vuelta + TIME '17:00', usado, 'EFECTIVO', 'MULTA', 'Pagado con la garantía'),
                (a.id_alquiler, a.vuelta + TIME '17:00', usado, 'EFECTIVO', 'DEVOLUCION_GARANTIA', 'Pagado con la garantía');
        END IF;
        IF a.multas > usado THEN
            INSERT INTO pago (id_alquiler, fecha_pago, monto, metodo_pago, concepto)
            VALUES (a.id_alquiler, a.vuelta + TIME '17:00', a.multas - usado, 'EFECTIVO', 'MULTA');
        END IF;
        IF a.garantia - usado - a.gar_devuelta > 0 THEN
            INSERT INTO pago (id_alquiler, fecha_pago, monto, metodo_pago, concepto)
            VALUES (a.id_alquiler, a.vuelta + TIME '17:05', a.garantia - usado - a.gar_devuelta, 'EFECTIVO', 'DEVOLUCION_GARANTIA');
        END IF;
    END LOOP;
END $$;

-- 2c) N.º 20: cobró la garantía al entregar, pero no pagó el alquiler ni la multa (queda con deuda).
INSERT INTO pago (id_alquiler, fecha_pago, monto, metodo_pago, concepto)
SELECT 20, MIN(d.fecha_inicio) + TIME '10:05', SUM(d.garantia), 'EFECTIVO', 'GARANTIA'
FROM detalle_alquiler d WHERE d.id_alquiler = 20
  AND NOT EXISTS (SELECT 1 FROM pago WHERE id_alquiler = 20 AND concepto = 'GARANTIA');

-- 3) Al mover las fechas, algunos arreglos pendientes ya empezaron: esos vestidos quedan EN MANTENIMIENTO
--    (la misma regla que aplica el sistema al guardar un arreglo). Los dados de baja no se tocan.
UPDATE vestido v SET estado = CASE
        WHEN EXISTS (SELECT 1 FROM mantenimiento m
                     WHERE m.id_vestido = v.id_vestido AND m.estado IN ('PENDIENTE', 'EN_PROCESO')
                       AND m.fecha_inicio <= CURRENT_DATE)
        THEN 'MANTENIMIENTO' ELSE 'OPERATIVO' END
WHERE v.estado <> 'BAJA';

COMMIT;

-- =====================================================================
-- Carga de datos ficticios - Tienda de alquiler de vestidos
-- 220 registros | 11 tablas (20 por tabla)
-- Ejecutar sobre tienda_vestidos DESPUÉS de 01_estructura.sql,
-- con las tablas vacías. Si hay un error antes del COMMIT: ROLLBACK.
-- =====================================================================

SET client_encoding = 'UTF8';
SET search_path TO tienda, public;
BEGIN;

-- 01 | cliente
INSERT INTO cliente (
    id_cliente, ci, nombres, apellidos, telefono, correo, direccion, fecha_registro, activo
) VALUES
    (1, '10000001', 'Maria', 'Lopez', '70000001', 'cliente1@example.com', 'Zona 2', '2026-10-01', TRUE),
    (2, '10000002', 'Andrea', 'Flores', '70000002', 'cliente2@example.com', 'Zona 3', '2026-10-01', TRUE),
    (3, '10000003', 'Carla', 'Mendoza', '70000003', 'cliente3@example.com', 'Zona 4', '2026-10-01', TRUE),
    (4, '10000004', 'Daniela', 'Vargas', '70000004', 'cliente4@example.com', 'Zona 5', '2026-10-01', TRUE),
    (5, '10000005', 'Gabriela', 'Rojas', '70000005', 'cliente5@example.com', 'Zona 1', '2026-10-01', TRUE),
    (6, '10000006', 'Lucia', 'Suarez', '70000006', 'cliente6@example.com', 'Zona 2', '2026-10-01', TRUE),
    (7, '10000007', 'Sofia', 'Romero', '70000007', 'cliente7@example.com', 'Zona 3', '2026-10-01', TRUE),
    (8, '10000008', 'Valeria', 'Perez', '70000008', 'cliente8@example.com', 'Zona 4', '2026-10-01', TRUE),
    (9, '10000009', 'Camila', 'Castro', '70000009', 'cliente9@example.com', 'Zona 5', '2026-10-01', TRUE),
    (10, '10000010', 'Elena', 'Rivera', '70000010', 'cliente10@example.com', 'Zona 1', '2026-10-01', TRUE),
    (11, '10000011', 'Paola', 'Molina', '70000011', 'cliente11@example.com', 'Zona 2', '2026-10-01', TRUE),
    (12, '10000012', 'Natalia', 'Ortiz', '70000012', 'cliente12@example.com', 'Zona 3', '2026-10-01', TRUE),
    (13, '10000013', 'Rosa', 'Salas', '70000013', 'cliente13@example.com', 'Zona 4', '2026-10-01', TRUE),
    (14, '10000014', 'Julia', 'Vega', '70000014', 'cliente14@example.com', 'Zona 5', '2026-10-01', TRUE),
    (15, '10000015', 'Isabel', 'Ramos', '70000015', 'cliente15@example.com', 'Zona 1', '2026-10-01', TRUE),
    (16, '10000016', 'Adriana', 'Silva', '70000016', 'cliente16@example.com', 'Zona 2', '2026-10-01', TRUE),
    (17, '10000017', 'Laura', 'Torres', '70000017', 'cliente17@example.com', 'Zona 3', '2026-10-01', TRUE),
    (18, '10000018', 'Claudia', 'Rios', '70000018', 'cliente18@example.com', 'Zona 4', '2026-10-01', TRUE),
    (19, '10000019', 'Teresa', 'Soto', '70000019', 'cliente19@example.com', 'Zona 5', '2026-10-01', TRUE),
    (20, '10000020', 'Patricia', 'Lara', '70000020', 'cliente20@example.com', 'Zona 1', '2026-10-01', FALSE);

-- 02 | empleado
INSERT INTO empleado (
    id_empleado, ci, nombres, apellidos, cargo, telefono, salario, activo
) VALUES
    (1, '20000001', 'Patricia', 'Lopez', 'Caja', '71000001', 3100, TRUE),
    (2, '20000002', 'Teresa', 'Flores', 'Inventario', '71000002', 3200, TRUE),
    (3, '20000003', 'Claudia', 'Mendoza', 'Administracion', '71000003', 3300, TRUE),
    (4, '20000004', 'Laura', 'Vargas', 'Ventas', '71000004', 3400, TRUE),
    (5, '20000005', 'Adriana', 'Rojas', 'Caja', '71000005', 3500, TRUE),
    (6, '20000006', 'Isabel', 'Suarez', 'Inventario', '71000006', 3600, TRUE),
    (7, '20000007', 'Julia', 'Romero', 'Administracion', '71000007', 3700, TRUE),
    (8, '20000008', 'Rosa', 'Perez', 'Ventas', '71000008', 3800, TRUE),
    (9, '20000009', 'Natalia', 'Castro', 'Caja', '71000009', 3900, TRUE),
    (10, '20000010', 'Paola', 'Rivera', 'Inventario', '71000010', 4000, TRUE),
    (11, '20000011', 'Elena', 'Molina', 'Administracion', '71000011', 4100, TRUE),
    (12, '20000012', 'Camila', 'Ortiz', 'Ventas', '71000012', 4200, TRUE),
    (13, '20000013', 'Valeria', 'Salas', 'Caja', '71000013', 4300, TRUE),
    (14, '20000014', 'Sofia', 'Vega', 'Inventario', '71000014', 4400, TRUE),
    (15, '20000015', 'Lucia', 'Ramos', 'Administracion', '71000015', 4500, TRUE),
    (16, '20000016', 'Gabriela', 'Silva', 'Ventas', '71000016', 4600, TRUE),
    (17, '20000017', 'Daniela', 'Torres', 'Caja', '71000017', 4700, TRUE),
    (18, '20000018', 'Carla', 'Rios', 'Inventario', '71000018', 4800, TRUE),
    (19, '20000019', 'Andrea', 'Soto', 'Administracion', '71000019', 4900, TRUE),
    (20, '20000020', 'Maria', 'Lara', 'Ventas', '71000020', 5000, FALSE);

-- 03 | categoria
INSERT INTO categoria (id_categoria, nombre, descripcion) VALUES
    (1, 'Matrimonio', 'Vestidos de Matrimonio'),
    (2, 'Graduacion', 'Vestidos de Graduacion'),
    (3, 'Quince años', 'Vestidos de Quince años'),
    (4, 'Gala', 'Vestidos de Gala'),
    (5, 'Coctel', 'Vestidos de Coctel'),
    (6, 'Civil', 'Vestidos de Civil'),
    (7, 'Madrina', 'Vestidos de Madrina'),
    (8, 'Dama de honor', 'Vestidos de Dama de honor'),
    (9, 'Fiesta', 'Vestidos de Fiesta'),
    (10, 'Noche', 'Vestidos de Noche'),
    (11, 'Ceremonia', 'Vestidos de Ceremonia'),
    (12, 'Vintage', 'Vestidos de Vintage'),
    (13, 'Bohemio', 'Vestidos de Bohemio'),
    (14, 'Sirena', 'Vestidos de Sirena'),
    (15, 'Princesa', 'Vestidos de Princesa'),
    (16, 'Corte A', 'Vestidos de Corte A'),
    (17, 'Imperio', 'Vestidos de Imperio'),
    (18, 'Formal', 'Vestidos de Formal'),
    (19, 'Tematico', 'Vestidos de Tematico'),
    (20, 'Pasarela', 'Vestidos de Pasarela');

-- 04 | talla
INSERT INTO talla (id_talla, nombre) VALUES
    (1, 'XXS'), (2, 'XS'), (3, 'S'), (4, 'M'), (5, 'L'),
    (6, 'XL'), (7, 'XXL'), (8, 'XXXL'), (9, '32'), (10, '34'),
    (11, '36'), (12, '38'), (13, '40'), (14, '42'), (15, '44'),
    (16, '46'), (17, '48'), (18, '50'), (19, '52'), (20, '54');

-- 05 | color
INSERT INTO color (id_color, nombre) VALUES
    (1, 'Rojo'), (2, 'Negro'), (3, 'Blanco'), (4, 'Azul'), (5, 'Verde'),
    (6, 'Rosado'), (7, 'Dorado'), (8, 'Plateado'), (9, 'Morado'), (10, 'Beige'),
    (11, 'Coral'), (12, 'Turquesa'), (13, 'Vino'), (14, 'Gris'), (15, 'Marfil'),
    (16, 'Lila'), (17, 'Fucsia'), (18, 'Celeste'), (19, 'Naranja'), (20, 'Champagne');
-- Color de muestra que se ve en pantalla
UPDATE color c SET muestra = m.hex FROM (VALUES
    ('Azul', '#2c4a8f'),
    ('Beige', '#d9c6a5'),
    ('Blanco', '#f1efea'),
    ('Celeste', '#9cc7e8'),
    ('Champagne', '#e6d3a8'),
    ('Coral', '#e9765f'),
    ('Dorado', '#c9a44c'),
    ('Fucsia', '#c2187a'),
    ('Gris', '#8a8f99'),
    ('Lila', '#b9a3d6'),
    ('Marfil', '#efe8d6'),
    ('Morado', '#5b2d82'),
    ('Naranja', '#e07a24'),
    ('Negro', '#1b1b22'),
    ('Plateado', '#c3c7ce'),
    ('Rojo', '#b3202a'),
    ('Rosado', '#eaa3b8'),
    ('Turquesa', '#2a9d9a'),
    ('Verde', '#2e6b45'),
    ('Vino', '#6b1a2b')
) AS m(nombre, hex) WHERE c.nombre = m.nombre;

-- 06 | vestido
INSERT INTO vestido (
    id_vestido, codigo, nombre, id_categoria, id_talla, id_color,
    precio_compra, precio_alquiler, garantia, estado
) VALUES
    (1, 'VES001', 'Vestido Matrimonio 01', 1, 1, 1, 2600, 650, 110, 'OPERATIVO'),
    (2, 'VES002', 'Vestido Gala 02', 4, 2, 2, 1400, 350, 120, 'OPERATIVO'),
    (3, 'VES003', 'Vestido Graduacion 03', 2, 3, 3, 1120, 280, 130, 'OPERATIVO'),
    (4, 'VES004', 'Vestido Quince años 04', 3, 4, 4, 2000, 500, 140, 'OPERATIVO'),
    (5, 'VES005', 'Vestido Coctel 05', 5, 5, 5, 800, 200, 150, 'OPERATIVO'),
    (6, 'VES006', 'Vestido Gala 06', 4, 6, 6, 1600, 400, 160, 'OPERATIVO'),
    (7, 'VES007', 'Vestido Gala 07', 4, 7, 7, 1280, 320, 170, 'OPERATIVO'),
    (8, 'VES008', 'Vestido Graduacion 08', 2, 8, 8, 1520, 380, 180, 'OPERATIVO'),
    (9, 'VES009', 'Vestido Gala 09', 4, 9, 9, 1680, 420, 190, 'OPERATIVO'),
    (10, 'VES010', 'Vestido Matrimonio 10', 1, 10, 10, 3200, 800, 200, 'OPERATIVO'),
    (11, 'VES011', 'Vestido Civil 11', 6, 11, 11, 1040, 260, 210, 'OPERATIVO'),
    (12, 'VES012', 'Vestido Madrina 12', 7, 12, 12, 1240, 310, 220, 'OPERATIVO'),
    (13, 'VES013', 'Vestido Dama de honor 13', 8, 13, 13, 1800, 450, 230, 'OPERATIVO'),
    (14, 'VES014', 'Vestido Fiesta 14', 9, 14, 14, 2200, 550, 240, 'OPERATIVO'),
    (15, 'VES015', 'Vestido Noche 15', 10, 15, 15, 1160, 290, 250, 'OPERATIVO'),
    (16, 'VES016', 'Vestido Ceremonia 16', 11, 16, 16, 1320, 330, 260, 'OPERATIVO'),
    (17, 'VES017', 'Vestido Vintage 17', 12, 17, 17, 2400, 600, 270, 'OPERATIVO'),
    (18, 'VES018', 'Vestido Bohemio 18', 13, 18, 18, 960, 240, 280, 'OPERATIVO'),
    (19, 'VES019', 'Vestido Sirena 19', 14, 19, 19, 1480, 370, 290, 'MANTENIMIENTO'),
    (20, 'VES020', 'Vestido Princesa 20', 15, 20, 20, 1920, 480, 300, 'BAJA');

-- 07 | alquiler
INSERT INTO alquiler (
    id_alquiler, id_cliente, id_empleado, fecha_registro, estado, observaciones
) VALUES
    (1, 1, 1, '2026-10-31 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (2, 2, 2, '2026-11-02 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (3, 3, 3, '2026-11-04 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (4, 4, 4, '2026-11-06 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (5, 5, 5, '2026-11-08 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (6, 6, 6, '2026-11-10 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (7, 7, 7, '2026-11-12 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (8, 8, 8, '2026-11-14 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (9, 9, 1, '2026-11-16 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (10, 10, 2, '2026-11-18 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (11, 11, 3, '2026-11-20 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (12, 12, 4, '2026-11-22 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (13, 13, 5, '2026-11-30 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (14, 14, 6, '2026-12-03 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (15, 1, 7, '2026-12-06 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (16, 2, 8, '2026-12-09 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (17, 3, 1, '2026-12-12 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (18, 4, 2, '2026-12-15 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (19, 5, 3, '2026-12-18 09:00:00', 'FINALIZADO', 'Cierre de alquiler'),
    (20, 6, 4, '2026-12-21 09:00:00', 'FINALIZADO', 'Cierre de alquiler');

-- 08 | detalle_alquiler (subtotal es columna generada: no se inserta)
INSERT INTO detalle_alquiler (
    id_detalle, id_alquiler, id_vestido, fecha_inicio, fecha_fin,
    precio_alquiler, descuento, garantia, estado
) VALUES
    (1, 1, 1, '2026-11-01', '2026-11-02', 650, 0, 110, 'DEVUELTO'),
    (2, 2, 2, '2026-11-03', '2026-11-04', 350, 0, 120, 'DEVUELTO'),
    (3, 3, 3, '2026-11-05', '2026-11-06', 280, 0, 130, 'DEVUELTO'),
    (4, 4, 4, '2026-11-07', '2026-11-08', 500, 20, 140, 'DEVUELTO'),
    (5, 5, 5, '2026-11-09', '2026-11-10', 200, 0, 150, 'DEVUELTO'),
    (6, 6, 6, '2026-11-11', '2026-11-12', 400, 0, 160, 'DEVUELTO'),
    (7, 7, 7, '2026-11-13', '2026-11-14', 320, 0, 170, 'DEVUELTO'),
    (8, 8, 8, '2026-11-15', '2026-11-16', 380, 20, 180, 'DEVUELTO'),
    (9, 9, 1, '2026-11-17', '2026-11-18', 650, 0, 110, 'DEVUELTO'),
    (10, 10, 2, '2026-11-19', '2026-11-20', 350, 0, 120, 'DEVUELTO'),
    (11, 11, 3, '2026-11-21', '2026-11-22', 280, 0, 130, 'DEVUELTO'),
    (12, 12, 4, '2026-11-23', '2026-11-24', 500, 20, 140, 'DEVUELTO'),
    (13, 13, 5, '2026-12-01', '2026-12-02', 200, 0, 150, 'DEVUELTO'),
    (14, 14, 6, '2026-12-04', '2026-12-05', 400, 0, 160, 'DEVUELTO'),
    (15, 15, 7, '2026-12-07', '2026-12-08', 320, 0, 170, 'DEVUELTO'),
    (16, 16, 8, '2026-12-10', '2026-12-11', 380, 20, 180, 'DEVUELTO'),
    (17, 17, 1, '2026-12-13', '2026-12-14', 650, 0, 110, 'DEVUELTO'),
    (18, 18, 2, '2026-12-16', '2026-12-17', 350, 0, 120, 'DEVUELTO'),
    (19, 19, 9, '2026-12-19', '2026-12-20', 420, 0, 190, 'DEVUELTO'),
    (20, 20, 10, '2026-12-22', '2026-12-23', 800, 20, 200, 'DEVUELTO');

-- 09 | pago
INSERT INTO pago (
    id_pago, id_alquiler, fecha_pago, monto, metodo_pago, concepto, referencia
) VALUES
    (1, 1, '2026-11-01 10:00:00', 650, 'EFECTIVO', 'ALQUILER', 'P001'),
    (2, 2, '2026-11-03 10:00:00', 350, 'TARJETA', 'ALQUILER', 'P002'),
    (3, 3, '2026-11-05 10:00:00', 100, 'TRANSFERENCIA', 'ANTICIPO', 'P003'),
    (4, 4, '2026-11-07 10:00:00', 480, 'QR', 'ALQUILER', 'P004'),
    (5, 5, '2026-11-09 10:00:00', 200, 'EFECTIVO', 'ALQUILER', 'P005'),
    (6, 6, '2026-11-11 10:00:00', 100, 'TARJETA', 'ANTICIPO', 'P006'),
    (7, 7, '2026-11-13 10:00:00', 320, 'TRANSFERENCIA', 'ALQUILER', 'P007'),
    (8, 8, '2026-11-15 10:00:00', 360, 'QR', 'ALQUILER', 'P008'),
    (9, 9, '2026-11-17 10:00:00', 100, 'EFECTIVO', 'ANTICIPO', 'P009'),
    (10, 10, '2026-11-19 10:00:00', 350, 'TARJETA', 'ALQUILER', 'P010'),
    (11, 11, '2026-11-21 10:00:00', 280, 'TRANSFERENCIA', 'ALQUILER', 'P011'),
    (12, 12, '2026-11-23 10:00:00', 100, 'QR', 'ANTICIPO', 'P012'),
    (13, 13, '2026-12-01 10:00:00', 200, 'EFECTIVO', 'ALQUILER', 'P013'),
    (14, 14, '2026-12-04 10:00:00', 400, 'TARJETA', 'ALQUILER', 'P014'),
    (15, 15, '2026-12-07 10:00:00', 100, 'TRANSFERENCIA', 'ANTICIPO', 'P015'),
    (16, 16, '2026-12-10 10:00:00', 360, 'QR', 'ALQUILER', 'P016'),
    (17, 13, '2026-12-02 12:00:00', 50, 'QR', 'GARANTIA', 'P017'),
    (18, 13, '2026-12-03 12:00:00', 50, 'QR', 'DEVOLUCION_GARANTIA', 'P018'),
    (19, 15, '2026-12-08 12:00:00', 50, 'QR', 'GARANTIA', 'P019'),
    (20, 15, '2026-12-09 12:00:00', 50, 'QR', 'DEVOLUCION_GARANTIA', 'P020');

-- 10 | devolucion (total_multa es columna generada: no se inserta)
INSERT INTO devolucion (
    id_devolucion, id_detalle, fecha_devolucion, estado_vestido,
    multa_retraso, multa_danio, observaciones
) VALUES
    (1, 1, '2026-11-02', 'BUENO', 0, 0, 'Inspeccion realizada'),
    (2, 2, '2026-11-04', 'BUENO', 0, 0, 'Inspeccion realizada'),
    (3, 3, '2026-11-07', 'BUENO', 50, 0, 'Inspeccion realizada'),
    (4, 4, '2026-11-08', 'MANCHADO', 0, 0, 'Inspeccion realizada'),
    (5, 5, '2026-11-10', 'DANADO', 0, 80, 'Inspeccion realizada'),
    (6, 6, '2026-11-13', 'BUENO', 50, 0, 'Inspeccion realizada'),
    (7, 7, '2026-11-14', 'BUENO', 0, 0, 'Inspeccion realizada'),
    (8, 8, '2026-11-16', 'MANCHADO', 0, 0, 'Inspeccion realizada'),
    (9, 9, '2026-11-19', 'BUENO', 50, 0, 'Inspeccion realizada'),
    (10, 10, '2026-11-20', 'DANADO', 0, 80, 'Inspeccion realizada'),
    (11, 11, '2026-11-22', 'BUENO', 0, 0, 'Inspeccion realizada'),
    (12, 12, '2026-11-25', 'MANCHADO', 50, 0, 'Inspeccion realizada'),
    (13, 13, '2026-12-02', 'BUENO', 0, 0, 'Inspeccion realizada'),
    (14, 14, '2026-12-05', 'BUENO', 0, 0, 'Inspeccion realizada'),
    (15, 15, '2026-12-09', 'DANADO', 50, 80, 'Inspeccion realizada'),
    (16, 16, '2026-12-11', 'MANCHADO', 0, 0, 'Inspeccion realizada'),
    (17, 17, '2026-12-14', 'BUENO', 0, 0, 'Inspeccion realizada'),
    (18, 18, '2026-12-18', 'BUENO', 50, 0, 'Inspeccion realizada'),
    (19, 19, '2026-12-20', 'BUENO', 0, 0, 'Inspeccion realizada'),
    (20, 20, '2026-12-23', 'DANADO', 0, 80, 'Inspeccion realizada');

-- 11 | mantenimiento
INSERT INTO mantenimiento (
    id_mantenimiento, id_vestido, tipo, fecha_inicio, fecha_fin, costo, descripcion, estado
) VALUES
    (1, 1, 'REPARACION', '2026-10-20', '2026-10-22', 45, 'Servicio de prenda', 'FINALIZADO'),
    (2, 2, 'AJUSTE', '2026-10-20', '2026-10-22', 50, 'Servicio de prenda', 'FINALIZADO'),
    (3, 3, 'LAVADO', '2026-10-20', '2026-10-22', 55, 'Servicio de prenda', 'FINALIZADO'),
    (4, 4, 'REPARACION', '2026-10-20', '2026-10-22', 60, 'Servicio de prenda', 'FINALIZADO'),
    (5, 5, 'AJUSTE', '2026-10-20', '2026-10-22', 65, 'Servicio de prenda', 'FINALIZADO'),
    (6, 6, 'LAVADO', '2026-10-20', '2026-10-22', 70, 'Servicio de prenda', 'FINALIZADO'),
    (7, 7, 'REPARACION', '2026-10-20', '2026-10-22', 75, 'Servicio de prenda', 'FINALIZADO'),
    (8, 8, 'AJUSTE', '2026-10-20', '2026-10-22', 80, 'Servicio de prenda', 'FINALIZADO'),
    (9, 9, 'LAVADO', '2026-10-20', '2026-10-22', 85, 'Servicio de prenda', 'FINALIZADO'),
    (10, 10, 'REPARACION', '2026-10-20', '2026-10-22', 90, 'Servicio de prenda', 'FINALIZADO'),
    (11, 11, 'AJUSTE', '2026-10-20', '2026-10-22', 95, 'Servicio de prenda', 'FINALIZADO'),
    (12, 12, 'LAVADO', '2026-10-20', '2026-10-22', 100, 'Servicio de prenda', 'FINALIZADO'),
    (13, 13, 'REPARACION', '2026-10-20', '2026-10-22', 105, 'Servicio de prenda', 'FINALIZADO'),
    (14, 14, 'AJUSTE', '2026-10-20', '2026-10-22', 110, 'Servicio de prenda', 'FINALIZADO'),
    (15, 15, 'LAVADO', '2026-10-20', '2026-10-22', 115, 'Servicio de prenda', 'FINALIZADO'),
    (16, 16, 'REPARACION', '2026-10-20', '2026-10-22', 120, 'Servicio de prenda', 'FINALIZADO'),
    (17, 17, 'AJUSTE', '2026-12-05', '2026-12-07', 125, 'Servicio de prenda', 'PENDIENTE'),
    (18, 18, 'LAVADO', '2026-12-05', NULL, 130, 'Servicio de prenda', 'PENDIENTE'),
    (19, 19, 'REPARACION', '2026-12-29', NULL, 135, 'Servicio de prenda', 'EN_PROCESO'),
    (20, 20, 'AJUSTE', '2026-12-29', '2026-12-30', 140, 'Servicio de prenda', 'FINALIZADO');

-- Ajustar las secuencias después de usar IDs explícitos.
SELECT setval(pg_get_serial_sequence('cliente', 'id_cliente'), (SELECT MAX(id_cliente) FROM cliente));
SELECT setval(pg_get_serial_sequence('empleado', 'id_empleado'), (SELECT MAX(id_empleado) FROM empleado));
SELECT setval(pg_get_serial_sequence('categoria', 'id_categoria'), (SELECT MAX(id_categoria) FROM categoria));
SELECT setval(pg_get_serial_sequence('talla', 'id_talla'), (SELECT MAX(id_talla) FROM talla));
SELECT setval(pg_get_serial_sequence('color', 'id_color'), (SELECT MAX(id_color) FROM color));
SELECT setval(pg_get_serial_sequence('vestido', 'id_vestido'), (SELECT MAX(id_vestido) FROM vestido));
SELECT setval(pg_get_serial_sequence('alquiler', 'id_alquiler'), (SELECT MAX(id_alquiler) FROM alquiler));
SELECT setval(pg_get_serial_sequence('detalle_alquiler', 'id_detalle'), (SELECT MAX(id_detalle) FROM detalle_alquiler));
SELECT setval(pg_get_serial_sequence('pago', 'id_pago'), (SELECT MAX(id_pago) FROM pago));
SELECT setval(pg_get_serial_sequence('devolucion', 'id_devolucion'), (SELECT MAX(id_devolucion) FROM devolucion));
SELECT setval(pg_get_serial_sequence('mantenimiento', 'id_mantenimiento'), (SELECT MAX(id_mantenimiento) FROM mantenimiento));

-- Confirmar la carga
COMMIT;

-- Verificar: cada tabla debe devolver 20 registros (220 en total).
SELECT 'cliente' AS tabla, COUNT(*) AS registros FROM cliente UNION ALL
SELECT 'empleado', COUNT(*) FROM empleado UNION ALL
SELECT 'categoria', COUNT(*) FROM categoria UNION ALL
SELECT 'talla', COUNT(*) FROM talla UNION ALL
SELECT 'color', COUNT(*) FROM color UNION ALL
SELECT 'vestido', COUNT(*) FROM vestido UNION ALL
SELECT 'alquiler', COUNT(*) FROM alquiler UNION ALL
SELECT 'detalle_alquiler', COUNT(*) FROM detalle_alquiler UNION ALL
SELECT 'pago', COUNT(*) FROM pago UNION ALL
SELECT 'devolucion', COUNT(*) FROM devolucion UNION ALL
SELECT 'mantenimiento', COUNT(*) FROM mantenimiento;

-- =====================================================================
-- Tienda de alquiler de vestidos - Actividad 02
-- Gestor: PostgreSQL
--
-- Uso:
--   1) Crear la base (una sola vez, conectado a "postgres"):
--        CREATE DATABASE tienda_vestidos ENCODING 'UTF8';
--   2) Ejecutar este script sobre tienda_vestidos (pgAdmin Query Tool o psql):
--        psql -U postgres -d tienda_vestidos -f 01_estructura.sql
--   3) Luego cargar los datos con 02_datos.sql
-- El script es re-ejecutable: elimina el esquema "tienda" y lo vuelve a crear.
-- =====================================================================

SET client_encoding = 'UTF8';

DROP SCHEMA IF EXISTS tienda CASCADE;
CREATE SCHEMA tienda;
SET search_path TO tienda, public;

-- Cliente
CREATE TABLE cliente (
    id_cliente      SERIAL PRIMARY KEY,
    ci              VARCHAR(15) UNIQUE NOT NULL,
    nombres         VARCHAR(80) NOT NULL,
    apellidos       VARCHAR(80) NOT NULL,
    telefono        VARCHAR(20),
    correo          VARCHAR(100),
    direccion       VARCHAR(150),
    fecha_registro  DATE DEFAULT CURRENT_DATE,
    activo          BOOLEAN NOT NULL DEFAULT TRUE
);

-- Empleado
CREATE TABLE empleado (
    id_empleado  SERIAL PRIMARY KEY,
    ci           VARCHAR(15) UNIQUE NOT NULL,
    nombres      VARCHAR(80) NOT NULL,
    apellidos    VARCHAR(80) NOT NULL,
    cargo        VARCHAR(50),
    telefono     VARCHAR(20),
    salario      NUMERIC(10,2) CHECK (salario >= 0),
    activo       BOOLEAN NOT NULL DEFAULT TRUE
);

-- Categoria
CREATE TABLE categoria (
    id_categoria  SERIAL PRIMARY KEY,
    nombre        VARCHAR(50) UNIQUE NOT NULL,
    descripcion   VARCHAR(200)
);

-- Talla
CREATE TABLE talla (
    id_talla  SERIAL PRIMARY KEY,
    nombre    VARCHAR(10) UNIQUE NOT NULL
);

-- Color
CREATE TABLE color (
    id_color  SERIAL PRIMARY KEY,
    nombre    VARCHAR(40) UNIQUE NOT NULL,
    muestra   VARCHAR(7) CHECK (muestra ~ '^#[0-9a-fA-F]{6}$')   -- color del punto de muestra en pantalla
);

-- Vestido
CREATE TABLE vestido (
    id_vestido         SERIAL PRIMARY KEY,
    codigo             VARCHAR(15) UNIQUE NOT NULL,
    nombre             VARCHAR(100) NOT NULL,
    descripcion        TEXT,
    id_categoria       INT NOT NULL REFERENCES categoria(id_categoria),
    id_talla           INT NOT NULL REFERENCES talla(id_talla),
    id_color           INT NOT NULL REFERENCES color(id_color),
    precio_compra      NUMERIC(10,2) CHECK (precio_compra >= 0),
    precio_alquiler    NUMERIC(10,2) NOT NULL CHECK (precio_alquiler > 0),
    garantia           NUMERIC(10,2) NOT NULL DEFAULT 0 CHECK (garantia >= 0),
    fecha_adquisicion  DATE DEFAULT CURRENT_DATE,
    estado             VARCHAR(20) NOT NULL DEFAULT 'OPERATIVO',
    CHECK (estado IN ('OPERATIVO','MANTENIMIENTO','BAJA'))
);

-- Alquiler
CREATE TABLE alquiler (
    id_alquiler     SERIAL PRIMARY KEY,
    id_cliente      INT NOT NULL REFERENCES cliente(id_cliente),
    id_empleado     INT NOT NULL REFERENCES empleado(id_empleado),
    fecha_registro  TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    estado          VARCHAR(20) NOT NULL DEFAULT 'RESERVADO',
    observaciones   TEXT,
    CHECK (estado IN ('RESERVADO','ENTREGADO','FINALIZADO','CANCELADO'))
);

-- Detalle alquiler
CREATE TABLE detalle_alquiler (
    id_detalle       SERIAL PRIMARY KEY,
    id_alquiler      INT NOT NULL REFERENCES alquiler(id_alquiler),
    id_vestido       INT NOT NULL REFERENCES vestido(id_vestido),
    fecha_inicio     DATE NOT NULL,
    fecha_fin        DATE NOT NULL,
    precio_alquiler  NUMERIC(10,2) NOT NULL CHECK (precio_alquiler > 0),
    descuento        NUMERIC(10,2) NOT NULL DEFAULT 0,
    garantia         NUMERIC(10,2) NOT NULL DEFAULT 0 CHECK (garantia >= 0),
    subtotal         NUMERIC(10,2) GENERATED ALWAYS AS (precio_alquiler - descuento) STORED,
    estado           VARCHAR(20) NOT NULL DEFAULT 'RESERVADO',
    CHECK (fecha_fin >= fecha_inicio),
    CHECK (descuento BETWEEN 0 AND precio_alquiler),
    CHECK (estado IN ('RESERVADO','ENTREGADO','DEVUELTO','CANCELADO'))
);

-- Pago
CREATE TABLE pago (
    id_pago      SERIAL PRIMARY KEY,
    id_alquiler  INT NOT NULL REFERENCES alquiler(id_alquiler),
    fecha_pago   TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    monto        NUMERIC(10,2) NOT NULL CHECK (monto > 0),
    metodo_pago  VARCHAR(20) NOT NULL,
    concepto     VARCHAR(30) NOT NULL,
    referencia   VARCHAR(100),
    CHECK (metodo_pago IN ('EFECTIVO','QR','TRANSFERENCIA','TARJETA')),
    CHECK (concepto IN ('ANTICIPO','ALQUILER','GARANTIA','MULTA','DEVOLUCION_GARANTIA'))
);

-- Devolucion
CREATE TABLE devolucion (
    id_devolucion     SERIAL PRIMARY KEY,
    id_detalle        INT UNIQUE NOT NULL REFERENCES detalle_alquiler(id_detalle),
    fecha_devolucion  DATE NOT NULL DEFAULT CURRENT_DATE,
    estado_vestido    VARCHAR(20) NOT NULL,
    multa_retraso     NUMERIC(10,2) NOT NULL DEFAULT 0 CHECK (multa_retraso >= 0),
    multa_danio       NUMERIC(10,2) NOT NULL DEFAULT 0 CHECK (multa_danio >= 0),
    observaciones     TEXT,
    total_multa       NUMERIC(10,2) GENERATED ALWAYS AS (multa_retraso + multa_danio) STORED,
    CHECK (estado_vestido IN ('BUENO','MANCHADO','DANADO'))
);

-- Mantenimiento
CREATE TABLE mantenimiento (
    id_mantenimiento  SERIAL PRIMARY KEY,
    id_vestido        INT NOT NULL REFERENCES vestido(id_vestido),
    tipo              VARCHAR(20) NOT NULL,
    fecha_inicio      DATE NOT NULL DEFAULT CURRENT_DATE,
    fecha_fin         DATE,
    costo             NUMERIC(10,2) NOT NULL DEFAULT 0 CHECK (costo >= 0),
    descripcion       TEXT,
    estado            VARCHAR(20) NOT NULL DEFAULT 'PENDIENTE',
    CHECK (fecha_fin >= fecha_inicio),
    CHECK (tipo IN ('LAVADO','REPARACION','AJUSTE')),
    CHECK (estado IN ('PENDIENTE','EN_PROCESO','FINALIZADO'))
);

-- =====================================================================
-- Brillo de Gala: usuarios del sistema y roles (inicio de sesión)
-- Ejecutar después de 01_estructura.sql y 02_datos.sql.
--
-- Roles:
--   admin    : administra todo (empleados, catálogos, usuarios, eliminar).
--              El superusuario «superadmin» es un admin protegido (ver al final).
--   empleado : atiende el mostrador (alquileres, pagos, devoluciones...).
--   cliente  : ve solo lo suyo; crea su propia cuenta desde la página de inicio.
--
-- Las contraseñas NO se guardan: se guarda un hash bcrypt (pgcrypto).
--   Guardar:    crypt('clave', gen_salt('bf', 10))
--   Verificar:  clave_hash = crypt('clave escrita', clave_hash)
-- =====================================================================

SET search_path TO tienda, public;

CREATE EXTENSION IF NOT EXISTS pgcrypto WITH SCHEMA public;

DROP TABLE IF EXISTS usuario;

CREATE TABLE usuario (
    id_usuario      SERIAL PRIMARY KEY,
    nombre_usuario  VARCHAR(30) NOT NULL,
    clave_hash      TEXT NOT NULL,
    rol             VARCHAR(10) NOT NULL CHECK (rol IN ('admin', 'empleado', 'cliente')),
    id_empleado     INT REFERENCES empleado(id_empleado),
    id_cliente      INT REFERENCES cliente(id_cliente),
    activo          BOOLEAN NOT NULL DEFAULT TRUE,
    debe_cambiar    BOOLEAN NOT NULL DEFAULT FALSE,   -- contraseña temporal: pedir cambio al ingresar
    protegido       BOOLEAN NOT NULL DEFAULT FALSE,   -- superusuario: no se borra ni se bloquea
    creado          TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ultimo_ingreso  TIMESTAMP,
    -- El personal se liga a un empleado; el cliente, a un cliente. Nunca a los dos.
    CONSTRAINT chk_usuario_persona CHECK (
        (rol = 'cliente' AND id_cliente IS NOT NULL AND id_empleado IS NULL) OR
        (rol <> 'cliente' AND id_empleado IS NOT NULL AND id_cliente IS NULL)
    )
);

-- Nombre de usuario único sin importar mayúsculas; una sola cuenta por persona.
CREATE UNIQUE INDEX ux_usuario_nombre ON usuario (lower(nombre_usuario));
CREATE UNIQUE INDEX ux_usuario_empleado ON usuario (id_empleado) WHERE id_empleado IS NOT NULL;
CREATE UNIQUE INDEX ux_usuario_cliente ON usuario (id_cliente) WHERE id_cliente IS NOT NULL;

-- ---------------------------------------------------------------------
-- Cuentas de demostración (datos ficticios). Contraseña de todas: Demo2026
-- Cámbiela o borre estas cuentas antes de usar el sistema de verdad.
-- ---------------------------------------------------------------------
INSERT INTO usuario (nombre_usuario, clave_hash, rol, id_empleado, id_cliente) VALUES
    ('cmendoza', crypt('Demo2026', gen_salt('bf', 10)), 'admin',    3, NULL),  -- Claudia Mendoza, Administración
    ('jromero',  crypt('Demo2026', gen_salt('bf', 10)), 'admin',    7, NULL),  -- Julia Romero, Administración
    ('lvargas',  crypt('Demo2026', gen_salt('bf', 10)), 'empleado', 4, NULL),  -- Laura Vargas, Ventas
    ('plopez',   crypt('Demo2026', gen_salt('bf', 10)), 'empleado', 1, NULL),  -- Patricia Lopez, Caja
    ('tflores',  crypt('Demo2026', gen_salt('bf', 10)), 'empleado', 2, NULL),  -- Teresa Flores, Inventario
    ('lsuarez',  crypt('Demo2026', gen_salt('bf', 10)), 'cliente',  NULL, 6),  -- Lucia Suarez
    ('grojas',   crypt('Demo2026', gen_salt('bf', 10)), 'cliente',  NULL, 5);  -- Gabriela Rojas

-- ---------------------------------------------------------------------
-- Superusuario: una cuenta de administrador protegida.
-- PostgreSQL impide (con disparadores) borrarla, bloquearla, quitarle el rol
-- de administrador, cambiarle el usuario o la persona, y borrar o dar de baja
-- a su empleado. Así nunca se queda la tienda sin alguien que administre.
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION fn_proteger_superusuario() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        IF OLD.protegido THEN
            RAISE EXCEPTION 'El superusuario % no se puede eliminar.', OLD.nombre_usuario USING ERRCODE = 'P0001';
        END IF;
        RETURN OLD;
    END IF;
    IF OLD.protegido AND (NOT NEW.protegido OR NOT NEW.activo OR NEW.rol <> 'admin'
                          OR NEW.id_empleado IS DISTINCT FROM OLD.id_empleado
                          OR lower(NEW.nombre_usuario) <> lower(OLD.nombre_usuario)) THEN
        RAISE EXCEPTION 'El superusuario % no se puede bloquear ni cambiar de rol.', OLD.nombre_usuario USING ERRCODE = 'P0001';
    END IF;
    RETURN NEW;
END $$;

DROP TRIGGER IF EXISTS tg_proteger_superusuario ON usuario;
CREATE TRIGGER tg_proteger_superusuario
    BEFORE UPDATE OR DELETE ON usuario
    FOR EACH ROW EXECUTE FUNCTION fn_proteger_superusuario();

CREATE OR REPLACE FUNCTION fn_proteger_empleado_superusuario() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT 1 FROM usuario u WHERE u.id_empleado = OLD.id_empleado AND u.protegido) THEN
        IF TG_OP = 'DELETE' THEN
            RAISE EXCEPTION 'El empleado del superusuario no se puede eliminar.' USING ERRCODE = 'P0001';
        ELSIF NOT NEW.activo THEN
            RAISE EXCEPTION 'El empleado del superusuario no se puede dar de baja.' USING ERRCODE = 'P0001';
        END IF;
    END IF;
    RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
END $$;

DROP TRIGGER IF EXISTS tg_proteger_empleado_superusuario ON empleado;
CREATE TRIGGER tg_proteger_empleado_superusuario
    BEFORE UPDATE OR DELETE ON empleado
    FOR EACH ROW EXECUTE FUNCTION fn_proteger_empleado_superusuario();

-- La persona del superusuario y su cuenta (contraseña de demostración: Demo2026; cámbiela al entrar).
WITH e AS (
    INSERT INTO empleado (ci, nombres, apellidos, cargo, activo)
    VALUES ('0000001', 'Administrador', 'General', 'Superusuario', TRUE)
    RETURNING id_empleado
)
INSERT INTO usuario (nombre_usuario, clave_hash, rol, id_empleado, protegido)
SELECT 'superadmin', crypt('Demo2026', gen_salt('bf', 10)), 'admin', id_empleado, TRUE FROM e;

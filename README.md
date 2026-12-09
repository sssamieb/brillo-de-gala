# Brillo de Gala · Alquiler de vestidos

Sistema web para una tienda de alquiler de vestidos de fiesta, graduación y novia. Está hecho en **ASP.NET Core MVC (.NET 10)** con **PostgreSQL**, para la Actividad 03 de Programación IV.

El personal registra alquileres, cobros, devoluciones y arreglos, y lleva la cuenta de clientes y vestidos. Los clientes entran a un portal donde ven sus alquileres y el catálogo.

## Qué hay en este repositorio

| Carpeta | Contenido |
|---|---|
| `TiendaVestidos/` | La solución de Visual Studio (`TiendaVestidos.slnx`) y el proyecto web. Su [README](TiendaVestidos/README.md) explica la estructura MVC, los módulos y las reglas del negocio. |
| `bd/` | Scripts de PostgreSQL para crear la base con datos de prueba. |
| `herramientas/` | `trazar_logo.py`: pasa una silueta (imagen en blanco y negro) a dibujo vectorial; así se hizo el logo. |

## Cómo hacerlo andar en tu computadora

### 1. Instalar lo necesario

- **SDK de .NET 10**: https://dotnet.microsoft.com/download. También sirve Visual Studio 2022/2026 con «Desarrollo de ASP.NET y web».
- **PostgreSQL 16 o superior**, con pgAdmin 4: https://www.postgresql.org/download/. Se probó con PostgreSQL 18. Anotá la contraseña que le pongas al usuario `postgres`.
- **Git**, para bajar el proyecto: https://git-scm.com.

### 2. Bajar el proyecto

```
git clone https://github.com/sssamieb/brillo-de-gala.git
cd brillo-de-gala
```

O en GitHub: botón verde **Code › Download ZIP** y descomprimir.

### 3. Crear la base de datos

**Con pgAdmin:**

1. Conectate a la base `postgres` y ejecutá: `CREATE DATABASE tienda_vestidos ENCODING 'UTF8';`
2. Abrí el Query Tool sobre `tienda_vestidos` y ejecutá, **en este orden**, los archivos de `bd/`:
   1. `01_estructura.sql`: las tablas.
   2. `02_datos.sql`: los datos de prueba (20 por tabla).
   3. `03_usuarios.sql`: las cuentas para entrar.
   4. `04_reglas.sql`: el concepto de pago para devolver lo pagado y los datos de prueba ajustados a las reglas de la tienda.

**O con la consola**, desde la carpeta del repositorio:

```
psql -U postgres -c "CREATE DATABASE tienda_vestidos ENCODING 'UTF8';"
psql -U postgres -d tienda_vestidos -f bd/01_estructura.sql
psql -U postgres -d tienda_vestidos -f bd/02_datos.sql
psql -U postgres -d tienda_vestidos -f bd/03_usuarios.sql
psql -U postgres -d tienda_vestidos -f bd/04_reglas.sql
```

### 4. Poner tu contraseña de PostgreSQL

La contraseña **no está en el código**: cada uno pone la suya en los *secretos de usuario*, que quedan solo en su computadora. Desde la carpeta `TiendaVestidos/TiendaVestidos`:

```
dotnet user-secrets set "ConnectionStrings:TiendaVestidos" "Host=localhost;Port=5432;Database=tienda_vestidos;Username=postgres;Password=TU_CONTRASEÑA;Search Path=tienda,public"
```

En Visual Studio también se puede: clic derecho en el proyecto › **Administrar secretos de usuario**.

### 5. Ejecutar

- **Visual Studio:** abrí `TiendaVestidos/TiendaVestidos.slnx` y presioná **F5**.
- **Consola:** desde la carpeta `TiendaVestidos`, ejecutá `dotnet run --project TiendaVestidos` y abrí http://localhost:5175.

Si la base no responde o la contraseña está mal, el sitio muestra una página que dice qué revisar.

## Cuentas para probar

Todas usan la contraseña **`Demo2026`**. Es solo para pruebas.

| Usuario | Rol | Qué puede hacer |
|---|---|---|
| `superadmin` | Administrador protegido | Todo. No se puede borrar ni bloquear. |
| `cmendoza` | Administrador | Todo, incluido Ajustes (usuarios, categorías, tallas y colores). |
| `lvargas` | Empleado | Alquileres, cobros, devoluciones, clientes, vestidos y arreglos. |
| `lsuarez` | Cliente | Su portal: sus alquileres, sus pagos y el catálogo. |

Hay más cuentas en el [README del proyecto](TiendaVestidos/README.md#cuentas-y-roles).

## Problemas comunes

| Qué pasa | Qué hacer |
|---|---|
| «No se pudo conectar a la base de datos» | Revisá que PostgreSQL esté encendido y que la contraseña del paso 4 sea la correcta. |
| `dotnet` no se reconoce | Falta instalar el SDK de .NET 10, o hay que cerrar y abrir la consola después de instalarlo. |
| Error al ejecutar `03_usuarios.sql` | Ejecutá antes `01_estructura.sql` y `02_datos.sql`, en ese orden y sobre la base `tienda_vestidos`. |
| El puerto 5175 está ocupado | Cerrá la otra ventana donde esté corriendo, o usá la dirección que muestra la consola. |

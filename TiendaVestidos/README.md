# Brillo de Gala: sistema web MVC de alquiler de vestidos

Actividad 03 de Programación IV. Es un sitio web en **ASP.NET Core MVC (.NET 10)** que trabaja sobre la base de datos PostgreSQL de la tienda de alquiler de vestidos, la misma que se entregó en Base de Datos II: 11 tablas con datos ficticios.

## Requisitos

- Visual Studio 2022/2026 con la carga de trabajo «Desarrollo de ASP.NET y web» (o el SDK de .NET 10).
- PostgreSQL 16 o superior (se probó con PostgreSQL 18) y pgAdmin 4.
- Paquete NuGet **Npgsql**. Está declarado en el `.csproj` y se descarga solo al compilar.

## 1. Restaurar la base de datos

Los scripts originales están en la carpeta `bd/` de la entrega:

| Script | Qué hace |
|---|---|
| `01_estructura.sql` | Crea el esquema `tienda` y las 11 tablas con sus claves y restricciones, tal como están en el script de Base de Datos II. |
| `02_datos.sql` | Carga los 220 registros ficticios (20 por tabla) en una transacción, ajusta las secuencias y muestra el conteo. |
| `03_usuarios.sql` | Agrega lo necesario para iniciar sesión: la extensión `pgcrypto` y la tabla `usuario` (cuentas, roles y contraseñas cifradas con bcrypt), con 7 cuentas de demostración. |
| `04_reglas.sql` | Agrega el concepto de pago `DEVOLUCION_PAGO` (lo que se devuelve si se cancela y no se llevó el vestido) y deja los datos de prueba coherentes con las reglas: fechas en el pasado y cuentas cerradas, salvo el alquiler N.º 20, que queda con deuda a propósito. |

En pgAdmin:

1. Conectado a la base `postgres`, ejecute: `CREATE DATABASE tienda_vestidos ENCODING 'UTF8';`
2. Abra el Query Tool sobre `tienda_vestidos` y ejecute `01_estructura.sql`.
3. Ejecute `02_datos.sql`. El último resultado debe mostrar 20 registros en cada tabla.
4. Ejecute `03_usuarios.sql`.
5. Ejecute `04_reglas.sql`.

> Las 11 tablas originales no cambian de columnas. Lo nuevo es la tabla `usuario` de `03_usuarios.sql`, que guarda las cuentas y se liga a `empleado` o a `cliente`, y un concepto más en la restricción de `pago` (`04_reglas.sql`).
> Si sus tablas están en el esquema `public` y no en `tienda`, también funciona, porque la conexión busca primero en `tienda` y después en `public`.

## 2. Configurar la conexión

En `appsettings.json` están el servidor, la base y el usuario, **sin contraseña**:

```json
"ConnectionStrings": {
  "TiendaVestidos": "Host=localhost;Port=5432;Database=tienda_vestidos;Username=postgres;Search Path=tienda,public"
}
```

La contraseña se guarda en los **secretos de usuario**, que quedan fuera del proyecto y no se incluyen en el ZIP. Hay dos formas de configurarla:

- **Visual Studio:** clic derecho en el proyecto `TiendaVestidos`, luego «Administrar secretos de usuario», y pegue:

  ```json
  {
    "ConnectionStrings:TiendaVestidos": "Host=localhost;Port=5432;Database=tienda_vestidos;Username=postgres;Password=SU_CONTRASEÑA;Search Path=tienda,public"
  }
  ```

- **Consola**, dentro de la carpeta del proyecto (`TiendaVestidos/TiendaVestidos`):

  ```
  dotnet user-secrets set "ConnectionStrings:TiendaVestidos" "Host=localhost;Port=5432;Database=tienda_vestidos;Username=postgres;Password=SU_CONTRASEÑA;Search Path=tienda,public"
  ```

Si la contraseña falta o está mal, el sitio no se cae: muestra una página que explica qué revisar.

## 3. Ejecutar

- **Visual Studio:** abra `TiendaVestidos.slnx` y presione F5 (perfil `https` o `http`).
- **Consola:** `dotnet run --project TiendaVestidos`. Después abra la dirección que aparece, por ejemplo `http://localhost:5175`.

## Cuentas y roles

Todas las páginas piden iniciar sesión. Hay tres roles:

| Rol | Qué ve | Cuentas de demostración |
|---|---|---|
| Administrador | Todo: inicio con cifras, mostrador, alquileres, pagos, devoluciones, clientes, vestidos, mantenimiento, catálogos, empleados, **usuarios y roles** y reportes. Es el único que borra registros. | `superadmin` (protegido), `cmendoza`, `jromero` |
| Empleado | Mostrador de hoy, alquileres, pagos, devoluciones, clientes, vestidos (sin crear ni borrar), mantenimiento y reportes. Los alquileres que registra quedan a su nombre. | `lvargas`, `plopez`, `tflores` |
| Cliente | Solo sus alquileres y pagos, su cuenta y el catálogo de vestidos libres por fechas. | `lsuarez`, `grojas` |

La contraseña de todas las cuentas de demostración es `Demo2026`. **Es solo para probar:** cámbiela o borre esas cuentas antes de usar el sistema de verdad.

- Los **clientes crean su propia cuenta** con «Crear una cuenta» en la página de inicio de sesión. Si el CI ya está en la tienda, la cuenta se liga a ese cliente solo si los nombres y apellidos coinciden.
- El **administrador da acceso al personal** desde el formulario del empleado («¿Va a entrar al sistema?»), al registrarlo o al editarlo. El sistema genera una contraseña temporal, la muestra una sola vez y pide cambiarla al entrar.
- En **Ajustes › Usuarios** están el personal (primero) y los clientes: ahí se da una contraseña nueva o se bloquea una cuenta.
- **Superusuario** `superadmin`: un administrador protegido. PostgreSQL (disparadores en `bd/03_usuarios.sql`) impide borrarlo, bloquearlo, quitarle el rol o dar de baja a su empleado; su contraseña solo la cambia él mismo.
- **¿Olvidó su contraseña?** (en el inicio de sesión): la persona escribe su usuario, su CI y el teléfono que tiene registrado en la tienda, y elige una contraseña nueva. Si los datos no coinciden, no se dice cuál falló. Si no recuerda el teléfono, el administrador puede restablecerla.
- Las contraseñas se guardan cifradas con bcrypt (`pgcrypto`), nunca en texto. Tras 10 intentos por minuto desde la misma dirección, el inicio de sesión responde «demasiadas solicitudes».
- En **Ajustes › Fotos del inicio de sesión** el administrador cambia las 4 fotos de la franja de la pantalla de entrada (y puede volver a las originales). Se guardan en `wwwroot/img/inicio/`.
- El botón de luna o sol cambia entre **modo claro y oscuro**; la elección se recuerda en el navegador. La primera vez sigue la configuración del sistema.

## Estructura (MVC)

```
TiendaVestidos/
├── Program.cs            Configuración: conexión, inyección de dependencias y cultura es-BO
├── Models/               Entidades (Cliente, Vestido, Alquiler…), estados permitidos y ViewModels
├── Views/                Vistas Razor (.cshtml), una carpeta por controlador, con Bootstrap 5
├── Controllers/          Reciben la solicitud HTTP, llaman a Data o Services y devuelven la vista
├── Data/                 Acceso a PostgreSQL con Npgsql y consultas parametrizadas (repositorios)
├── Services/             Reglas del negocio: disponibilidad, transacciones, saldos y estados
└── wwwroot/              CSS, JavaScript, librerías del cliente y fuente Figtree (licencia SIL OFL, incluidas para funcionar sin internet)
```

Flujo: **Navegador → Controller → Service/Repositorio (Data) → PostgreSQL**. El controlador devuelve una vista con el resultado. Las vistas nunca acceden a la base de datos.

## Módulos

| Módulo | Funciones |
|---|---|
| Inicio | Menú y resumen: ingresos del mes, saldo pendiente, vestidos por devolver, reservas e inventario. |
| Clientes y empleados | Listar, buscar, registrar, editar, ver detalle y eliminar. Solo se elimina si no tiene alquileres; si tiene, se informa y se sugiere desactivarlo. |
| Catálogos | Categorías, tallas y colores. Se eliminan solo si ningún vestido los usa. |
| Vestidos | Listar, buscar, filtrar por categoría, talla, color y estado, registrar, editar, ficha con historial, y consultar disponibilidad por fechas. Cada vestido puede tener una **foto** (JPG, PNG o WEBP), que se elige, se arrastra al formulario o se suelta sobre la tarjeta del vestido en la lista; antes de subirla se recorta en el navegador (mover, acercar y girar) y se achica y se guarda en `wwwroot/img/vestidos/<id>.jpg`, sin cambiar las tablas de la base. |
| Alquileres | Cliente y empleado activos, uno o más vestidos con fechas, precio, descuento y garantía, guardados en **una transacción**. Estados: RESERVADO → ENTREGADO → FINALIZADO, o CANCELADO. |
| Pagos | ANTICIPO, ALQUILER, GARANTIA, MULTA y DEVOLUCION_GARANTIA, con método y referencia. No permite cobrar ni devolver de más. |
| Devoluciones | Una por vestido entregado: fecha, estado (BUENO, MANCHADO o DANADO) y multas. El vestido pasa a DEVUELTO y el alquiler se finaliza cuando vuelven todos. |
| Mantenimiento | LAVADO, REPARACION o AJUSTE, con fechas, costo y estado. Bloquea alquileres en esas fechas y coordina el estado de la prenda. |
| Reportes | 1) Vestidos disponibles por fechas, categoría y talla. 2) Historial por cliente. 3) Pendientes de devolución. 4) Pagos y saldos. 5) Ingresos por alquiler. |

## Reglas del negocio implementadas

- **Disponibilidad**, con fechas inclusivas. Un vestido se puede alquilar solo si:
  - está OPERATIVO;
  - no tiene un detalle RESERVADO o ENTREGADO, de un alquiler no cancelado, que se cruce con las fechas;
  - no tiene una entrega vencida sin devolver;
  - no tiene un mantenimiento PENDIENTE o EN_PROCESO en esas fechas (sin fecha de fin significa bloqueo indefinido).

  Se verifica otra vez al guardar, con la fila del vestido bloqueada (`SELECT … FOR UPDATE`).
- Validación en el servidor de:
  - `fecha_fin >= fecha_inicio`;
  - precio mayor a cero;
  - garantía, multas y costos no negativos;
  - descuento entre 0 y el precio;
  - montos con hasta 2 decimales.
- `subtotal` y `total_multa` **no se escriben nunca**: los calcula PostgreSQL, porque son columnas generadas.
- **Saldo del alquiler** = subtotales − (pagos ANTICIPO + ALQUILER − DEVOLUCION_PAGO). La garantía y las multas se llevan por separado. DEVOLUCION_GARANTIA y DEVOLUCION_PAGO son salidas de dinero.
- **Se cobra por día**: el precio del vestido es por día y el detalle guarda el total (precio por día × días). Lo lleva el viernes y lo devuelve el sábado es 1 día.
- **Un día libre para lavar** entre dos alquileres del mismo vestido.
- **Entrega**: desde el día anterior al inicio y con el alquiler pagado y la garantía cobrada. Solo el administrador puede entregar sin cobrar.
- **Garantía devuelta antes de entregar**: se permite (corrige un cobro equivocado), pero la garantía vuelve a quedar pendiente: hay que cobrarla otra vez (hasta lo exigido menos lo que hay en caja) para entregar.
- **Deshacer una entrega**: solo el administrador. Una reserva cuyas fechas ya pasaron no se entrega: se cancela y se registra otra con fechas nuevas.
- **Duración**: un vestido se alquila hasta 60 días y se reserva con hasta un año de anticipación (por internet, hasta 15 días).
- **Sesión**: en cada página se revisa la cuenta en la base. Si la bloquean, dan de baja a la persona, le cambian el rol o la contraseña, la sesión se cierra en ese momento. Con contraseña temporal, cualquier página lleva a «Cambiar contraseña».
- **Recuperar contraseña** (CI + teléfono): solo clientes. El personal pide al administrador que se la restablezca. Para crear la cuenta de alguien que ya es cliente de la tienda hay que escribir el teléfono que dejó registrado.
- **Reservas que nadie retiró**: aparecen en «Hoy» como «No vinieron a retirar», con el botón para cancelarlas.
- **Cancelar sin llevarse el vestido**: se le devuelve lo pagado y la garantía («Devolver al cliente»).
- **Al terminar**: la garantía paga lo que se deba (saldo y multas) y se devuelve el resto. Un alquiler FINALIZADO que todavía debe se marca «Con deuda» y aparece en Reportes › Pagos y saldos › Terminados con deuda.
- **Reglas que cambia el administrador** (Ajustes › Reglas de la tienda, guardadas en `App_Data/reglas.json`):
  - multa por día de atraso (Bs 50): al recibir un vestido atrasado se sugiere días × multa;
  - descuento máximo que puede dar un empleado (10 %); el empleado no cambia precios ni garantías;
  - reservas por internet: hasta 2 a la vez por cliente, hasta 3 meses antes, y 48 horas para pagar el anticipo; si no paga, la reserva se cancela sola (un servicio de fondo lo revisa cada hora).
- Las operaciones de varios pasos (alquiler con sus detalles, entrega, cancelación, devolución, pagos y mantenimiento) usan transacciones: si algo falla, se revierte todo.
- Todas las consultas son **parametrizadas** (`@parametro`). El código y el repositorio no contienen contraseñas.

## Pruebas realizadas

Se probaron los 10 casos obligatorios de la consigna, con casos aceptados y rechazados, sobre una copia de la base con los datos originales. Los reportes 1 y 4 dan los mismos resultados que las consultas 17 y 18 del solucionario de Base de Datos II.

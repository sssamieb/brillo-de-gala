using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using TiendaVestidos.Data;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers;

// Empleados (/Empleado): registrar, editar, ficha y dar de baja; también darles acceso al sistema.
// Solo el administrador. Las consultas están en Data/PersonaRepositorio.cs (EmpleadoRepositorio).
[Authorize(Roles = Roles.Admin)]
public class EmpleadoController(EmpleadoRepositorio repo, AlquilerRepositorio alquileres, UsuarioRepositorio usuarios) : BaseController
{
    // La lista del personal está en Usuarios, pestaña «Personal de la tienda».
    public IActionResult Index() => RedirectToAction("Index", "Usuario", new { ver = UsuarioController.VerPersonal });

    public async Task<IActionResult> Details(int id)
    {
        var empleado = await repo.ObtenerAsync(id);
        if (empleado is null) return NotFound();
        ViewBag.Alquileres = await alquileres.ListarAsync(null, null, idEmpleado: id);
        ViewBag.Cuenta = await usuarios.DeEmpleadoAsync(id);
        if (Request.Headers["X-Ficha"] == "1") return PartialView("_Modal", empleado);
        return View(empleado);
    }

    public IActionResult Create()
    {
        ViewBag.Acceso = new AccesoEmpleado();
        return View(new Empleado());
    }

    // Un solo formulario: los datos del empleado y, si va a entrar al sistema, su cuenta.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Empleado empleado, [Bind(Prefix = "Acceso")] AccesoEmpleado acceso)
    {
        await ValidarAccesoAsync(empleado, acceso);
        if (!ModelState.IsValid) return Formulario("Create", empleado, acceso);
        int id;
        try { id = await repo.CrearAsync(empleado); }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ValorDuplicado)
        {
            ModelState.AddModelError(nameof(Empleado.Ci), "Ya existe un empleado con ese CI.");
            return Formulario("Create", empleado, acceso);
        }
        var mensaje = $"{empleado.NombreCompleto} quedó registrado.";
        if (acceso.Entra) mensaje += await CrearCuentaAsync(id, acceso);
        Exito(mensaje);
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var empleado = await repo.ObtenerAsync(id);
        if (empleado is null) return NotFound();
        ViewBag.Cuenta = await usuarios.DeEmpleadoAsync(id);
        ViewBag.Acceso = new AccesoEmpleado();
        return View(empleado);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Empleado empleado, [Bind(Prefix = "Acceso")] AccesoEmpleado acceso)
    {
        if (id != empleado.IdEmpleado) return BadRequest();
        var cuenta = await usuarios.DeEmpleadoAsync(id);
        if (cuenta is not null) acceso = new AccesoEmpleado();   // ya tiene cuenta: esa parte no se toca aquí
        if (cuenta is { Protegido: true } && !empleado.Activo)
            ModelState.AddModelError(nameof(Empleado.Activo), "El empleado del superusuario no se puede dar de baja.");
        await ValidarAccesoAsync(empleado, acceso);
        if (!ModelState.IsValid) { ViewBag.Cuenta = cuenta; return Formulario("Edit", empleado, acceso); }
        try
        {
            if (await repo.ActualizarAsync(empleado) == 0) return NotFound();
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ValorDuplicado)
        {
            ModelState.AddModelError(nameof(Empleado.Ci), "Ya existe otro empleado con ese CI.");
            ViewBag.Cuenta = cuenta;
            return Formulario("Edit", empleado, acceso);
        }
        var mensaje = "Cambios guardados.";
        if (acceso.Entra) mensaje += await CrearCuentaAsync(id, acceso);
        Exito(mensaje);
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<bool> EsSuperusuarioAsync(int idEmpleado) =>
        await usuarios.DeEmpleadoAsync(idEmpleado) is { Protegido: true };

    private async Task ValidarAccesoAsync(Empleado empleado, AccesoEmpleado acceso)
    {
        if (!acceso.Entra) return;
        if (string.IsNullOrWhiteSpace(acceso.NombreUsuario))
        {
            acceso.NombreUsuario = await usuarios.SugerirUsuarioAsync(empleado.Nombres, empleado.Apellidos);
            ModelState.Remove("Acceso.NombreUsuario");
        }
        if (!empleado.Activo)
            ModelState.AddModelError("Acceso.Rol", "Un empleado inactivo no puede entrar al sistema. Márquelo como activo o elija «No».");
        if (string.IsNullOrWhiteSpace(acceso.NombreUsuario))
            ModelState.AddModelError("Acceso.NombreUsuario", "Escriba el nombre de usuario con el que va a entrar.");
        else if (ModelState.GetFieldValidationState("Acceso.NombreUsuario") != Microsoft.AspNetCore.Mvc.ModelBinding.ModelValidationState.Invalid
                 && !await usuarios.NombreLibreAsync(acceso.NombreUsuario))
            ModelState.AddModelError("Acceso.NombreUsuario", "Ese nombre de usuario ya lo usa otra persona. Elija otro.");
    }

    // Crea la cuenta y deja la contraseña temporal para mostrarla una sola vez en la ficha.
    private async Task<string> CrearCuentaAsync(int idEmpleado, AccesoEmpleado acceso)
    {
        var (resultado, clave) = await usuarios.CrearPersonalAsync(new UsuarioNuevo
        {
            IdEmpleado = idEmpleado, Rol = acceso.Rol!, NombreUsuario = acceso.NombreUsuario!.Trim(), DebeCambiar = acceso.DebeCambiar,
        });
        if (!resultado.Exito) return " No se pudo crear su cuenta: " + string.Join(" ", resultado.Errores);
        TempData["ClaveTemporal"] = $"{acceso.NombreUsuario.Trim()}|{clave}";
        return $" Ya puede entrar al sistema como «{acceso.NombreUsuario.Trim()}».";
    }

    private ViewResult Formulario(string vista, Empleado empleado, AccesoEmpleado acceso)
    {
        ViewBag.Acceso = acceso;
        return View(vista, empleado);
    }

    public async Task<IActionResult> Delete(int id)
    {
        var empleado = await repo.ObtenerAsync(id);
        if (empleado is null) return NotFound();
        if (await EsSuperusuarioAsync(id))
        {
            Aviso("El empleado del superusuario no se puede eliminar.");
            return RedirectToAction(nameof(Details), new { id });
        }
        ViewBag.Referencias = await repo.ContarAlquileresAsync(id);
        return View(empleado);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        if (await EsSuperusuarioAsync(id))
        {
            Aviso("El empleado del superusuario no se puede eliminar.");
            return RedirectToAction(nameof(Details), new { id });
        }
        var referencias = await repo.ContarAlquileresAsync(id);
        if (referencias > 0)
        {
            Aviso($"No se puede eliminar: el empleado registró {referencias} alquiler(es). Puede marcarlo como inactivo.");
            return RedirectToAction(nameof(Details), new { id });
        }
        try
        {
            await repo.EliminarAsync(id);
            Exito("Empleado eliminado.");
            return RedirectToAction(nameof(Index));
        }
        catch (PostgresException ex) when (ex.SqlState == ErroresBaseDatos.ClaveForanea)
        {
            Aviso("No se puede eliminar: el empleado está relacionado con otras operaciones.");
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}

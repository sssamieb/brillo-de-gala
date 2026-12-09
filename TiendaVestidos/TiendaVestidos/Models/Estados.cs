namespace TiendaVestidos.Models;

// Valores permitidos por las restricciones CHECK de la base de datos.
// Se usan en las listas desplegables y en las validaciones del servidor.
public static class Estados
{
    public static class Vestido
    {
        public const string Operativo = "OPERATIVO";
        public const string Mantenimiento = "MANTENIMIENTO";
        public const string Baja = "BAJA";
        public static readonly string[] Todos = [Operativo, Mantenimiento, Baja];
    }

    public static class Alquiler
    {
        public const string Reservado = "RESERVADO";
        public const string Entregado = "ENTREGADO";
        public const string Finalizado = "FINALIZADO";
        public const string Cancelado = "CANCELADO";
        public static readonly string[] Todos = [Reservado, Entregado, Finalizado, Cancelado];
        // Nota con la que empiezan las observaciones de las reservas que hace el cliente desde el portal.
        public const string NotaReservaWeb = "Reserva hecha por el cliente desde el portal.";
    }

    public static class Detalle
    {
        public const string Reservado = "RESERVADO";
        public const string Entregado = "ENTREGADO";
        public const string Devuelto = "DEVUELTO";
        public const string Cancelado = "CANCELADO";
    }

    public static class Mantenimiento
    {
        public const string Pendiente = "PENDIENTE";
        public const string EnProceso = "EN_PROCESO";
        public const string Finalizado = "FINALIZADO";
        public static readonly string[] Todos = [Pendiente, EnProceso, Finalizado];
        public static readonly string[] Tipos = ["LAVADO", "REPARACION", "AJUSTE"];
    }

    public static class Devolucion
    {
        public static readonly string[] EstadosVestido = ["BUENO", "MANCHADO", "DANADO"];
    }

    public static class Pago
    {
        public const string Anticipo = "ANTICIPO";
        public const string Alquiler = "ALQUILER";
        public const string Garantia = "GARANTIA";
        public const string Multa = "MULTA";
        public const string DevolucionGarantia = "DEVOLUCION_GARANTIA";
        public const string DevolucionPago = "DEVOLUCION_PAGO";   // lo pagado que se devuelve si se cancela y no se llevó el vestido
        public static readonly string[] Conceptos = [Anticipo, Alquiler, Garantia, Multa, DevolucionGarantia, DevolucionPago];
        public static bool EsSalida(string concepto) => concepto is DevolucionGarantia or DevolucionPago;
        // Movimiento interno: la multa o el saldo se pagan con la garantía (no entra ni sale plata de la caja).
        public const string PagadoConGarantia = "Pagado con la garantía";
        public static readonly string[] Metodos = ["EFECTIVO", "QR", "TRANSFERENCIA", "TARJETA"];
    }

    // Texto legible para mostrar en pantalla (EN_PROCESO -> En proceso).
    public static string Texto(string? valor) => valor switch
    {
        null or "" => "",
        "DANADO" => "Dañado",
        "QR" => "QR",
        "DEVOLUCION_GARANTIA" => "Devolución de garantía",
        "DEVOLUCION_PAGO" => "Devolución de lo pagado",
        "GARANTIA" => "Garantía",
        "REPARACION" => "Reparación",
        _ => char.ToUpper(valor[0]) + valor[1..].ToLower().Replace('_', ' ')
    };

    // Color de la etiqueta (badge de Bootstrap) según el estado.
    public static string Color(string? valor) => valor switch
    {
        "OPERATIVO" or "FINALIZADO" or "DEVUELTO" or "BUENO" => "success",
        "RESERVADO" or "PENDIENTE" => "info",
        "ENTREGADO" or "EN_PROCESO" or "MANTENIMIENTO" or "MANCHADO" => "warning",
        "CANCELADO" or "BAJA" or "DANADO" => "danger",
        _ => "secondary"
    };
}

# Brillo de Gala - imagen para publicar el sistema en Render (u otro servicio con Docker).
# La cadena de conexión NO va aquí: se configura en Render como variable ConnectionStrings__TiendaVestidos.

# 1) Compilar y publicar
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY TiendaVestidos/TiendaVestidos/TiendaVestidos.csproj TiendaVestidos/TiendaVestidos/
RUN dotnet restore TiendaVestidos/TiendaVestidos/TiendaVestidos.csproj
COPY TiendaVestidos/TiendaVestidos/ TiendaVestidos/TiendaVestidos/
RUN dotnet publish TiendaVestidos/TiendaVestidos/TiendaVestidos.csproj -c Release -o /app --no-restore

# 2) Ejecutar
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# Hora de Bolivia: sin esto el servidor usa UTC y desde las 20:00 creería que ya es mañana.
ENV TZ=America/La_Paz \
    ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app .
ENTRYPOINT ["dotnet", "TiendaVestidos.dll"]

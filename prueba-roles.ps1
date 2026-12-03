# Prueba de permisos por rol (con el back corriendo: dotnet run)
# Uso:  powershell -ExecutionPolicy Bypass -File .\prueba-roles.ps1 -Contrasena "la-del-admin"
param(
    [string]$Api = "http://localhost:5087",
    [string]$Contrasena = "admin2026"
)
$ErrorActionPreference = "Stop"
$bien = 0; $mal = 0
function Revisar([string]$texto, [bool]$ok) {
    if ($ok) { $script:bien++; Write-Host "  OK     $texto" -ForegroundColor Green }
    else { $script:mal++; Write-Host "  FALLA  $texto" -ForegroundColor Red }
}
function Codigo([scriptblock]$llamada) {
    try { & $llamada | Out-Null; return 200 }
    catch { if ($_.Exception.Response) { return [int]$_.Exception.Response.StatusCode }; throw }
}
function Json($o) { $o | ConvertTo-Json -Compress -Depth 5 }
function Entrar($usuario, $contrasena) {
    Invoke-RestMethod "$Api/api/sesion/entrar" -Method Post -ContentType "application/json" -Body (Json @{ usuario = $usuario; contrasena = $contrasena }) -SessionVariable sesion | Out-Null
    return $sesion
}

$admin = Entrar "admin" $Contrasena
# Usuarios de prueba (si ya existen, se reactivan y se les pone la contrasena)
$lista = Invoke-RestMethod "$Api/api/usuarios" -WebSession $admin
foreach ($u in @(@{ usuario = "prueba.consulta"; rol = "consulta" }, @{ usuario = "prueba.recepcion"; rol = "recepcion_empaque" })) {
    $existe = $lista | Where-Object { $_.usuario -eq $u.usuario }
    if ($existe) {
        Invoke-RestMethod "$Api/api/usuarios/$($existe.id)" -Method Put -ContentType "application/json" -Body (Json @{ rol = $u.rol; activo = $true; contrasena = "prueba123" }) -WebSession $admin | Out-Null
    } else {
        Invoke-RestMethod "$Api/api/usuarios" -Method Post -ContentType "application/json" -Body (Json @{ usuario = $u.usuario; rol = $u.rol; contrasena = "prueba123" }) -WebSession $admin | Out-Null
    }
}

Write-Host "Consulta:"
$consulta = Entrar "prueba.consulta" "prueba123"
$ordenes = Invoke-RestMethod "$Api/api/ordenes" -WebSession $consulta
Revisar "Puede ver las ordenes ($(@($ordenes).Count))" ($true)
Revisar "No puede crear: 403" ((Codigo { Invoke-RestMethod "$Api/api/ordenes" -Method Post -ContentType "application/json" -Body "{}" -WebSession $consulta }) -eq 403)
Revisar "No puede dar de alta un proveedor: 403" ((Codigo { Invoke-RestMethod "$Api/api/proveedores" -Method Post -ContentType "application/json" -Body (Json @{ nombre = "X" }) -WebSession $consulta }) -eq 403)
Revisar "No puede ver usuarios: 403" ((Codigo { Invoke-RestMethod "$Api/api/usuarios" -WebSession $consulta }) -eq 403)

Write-Host "Recepcion:"
$recep = Entrar "prueba.recepcion" "prueba123"
$suyas = @(Invoke-RestMethod "$Api/api/ordenes" -WebSession $recep)
$conPrecio = @($suyas | Where-Object { $_.precioCentavos -ne 0 -or $_.precioSegundaCentavos -ne 0 -or @($_.lotesSegundas).Count -gt 0 })
Revisar "Ve las ordenes SIN precios ($($suyas.Count) ordenes, $($conPrecio.Count) con precio)" ($conPrecio.Count -eq 0)
Revisar "No puede editar: 403" ((Codigo { Invoke-RestMethod "$Api/api/ordenes/1" -Method Patch -ContentType "application/json" -Body "{}" -WebSession $recep }) -eq 403)
Revisar "No puede agendar: 403" ((Codigo { Invoke-RestMethod "$Api/api/ordenes/1/cita" -Method Put -ContentType "application/json" -Body (Json @{ citaConfirmada = $null }) -WebSession $recep }) -eq 403)
$admin2 = Invoke-RestMethod "$Api/api/ordenes" -WebSession $admin
Revisar "El admin si ve precios" (@($admin2 | Where-Object { $_.precioCentavos -gt 0 }).Count -gt 0 -or @($admin2).Count -eq 0)

# Limpieza: se desactivan los de prueba
foreach ($u in (Invoke-RestMethod "$Api/api/usuarios" -WebSession $admin | Where-Object { $_.usuario -like "prueba.*" })) {
    Invoke-RestMethod "$Api/api/usuarios/$($u.id)" -Method Put -ContentType "application/json" -Body (Json @{ activo = $false }) -WebSession $admin | Out-Null
}
Write-Host ""
Write-Host "$bien bien, $mal con falla"
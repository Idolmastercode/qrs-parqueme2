# Prueba de usuarios y sesiones (con el back corriendo: dotnet run)
# Uso:
#   .\prueba-usuarios.ps1                         primera vez (admin / admin)
#   .\prueba-usuarios.ps1 -Contrasena "otra"      si ya cambiaste la del admin
param(
    [string]$Api = "http://localhost:5087",
    [string]$Contrasena = "admin",
    [string]$NuevaAdmin = "admin2026"
)
$ErrorActionPreference = "Stop"
$bien = 0; $mal = 0

function Revisar([string]$texto, [bool]$ok) {
    if ($ok) { $script:bien++; Write-Host "  OK     $texto" -ForegroundColor Green }
    else { $script:mal++; Write-Host "  FALLA  $texto" -ForegroundColor Red }
}
# Corre la llamada y regresa el codigo HTTP (200 si salio bien)
function Codigo([scriptblock]$llamada) {
    try { & $llamada | Out-Null; return 200 }
    catch { if ($_.Exception.Response) { return [int]$_.Exception.Response.StatusCode }; throw }
}
function Json($o) { $o | ConvertTo-Json -Compress }
function Post($ruta, $cuerpo, $sesion) {
    Invoke-RestMethod "$Api$ruta" -Method Post -ContentType "application/json; charset=utf-8" -Body (Json $cuerpo) -WebSession $sesion
}

Write-Host "Sesion:"
Revisar "Sin sesion: /api/sesion responde 401" ((Codigo { Invoke-RestMethod "$Api/api/sesion" }) -eq 401)
Revisar "Contrasena mala: 401" ((Codigo { Invoke-RestMethod "$Api/api/sesion/entrar" -Method Post -ContentType "application/json" -Body (Json @{ usuario = "admin"; contrasena = "mala" }) }) -eq 401)

$yo = Invoke-RestMethod "$Api/api/sesion/entrar" -Method Post -ContentType "application/json" -Body (Json @{ usuario = "admin"; contrasena = $Contrasena }) -SessionVariable admin
Revisar "Entra el admin (rol: $($yo.rol))" ($yo.rol -eq "admin")
$yo2 = Invoke-RestMethod "$Api/api/sesion" -WebSession $admin
Revisar "Con la cookie, /api/sesion dice quien soy: $($yo2.nombre)" ($yo2.usuario -eq "admin")

if ($yo.debeCambiarContrasena) {
    $c = Post "/api/sesion/contrasena" @{ actual = $Contrasena; nueva = $NuevaAdmin } $admin
    Revisar "Primera vez: se cambia la contrasena del admin a '$NuevaAdmin'" (-not $c.debeCambiarContrasena)
    $Contrasena = $NuevaAdmin
}

Write-Host "Usuarios:"
$cod = Codigo { Post "/api/usuarios" @{ usuario = "prueba.recepcion"; nombre = "Prueba Recepcion"; rol = "recepcion_empaque"; contrasena = "recep123" } $admin }
Revisar "Crear usuario de prueba (200, o 409 si ya existia)" ($cod -eq 200 -or $cod -eq 409)
Revisar "Usuario repetido: 409" ((Codigo { Post "/api/usuarios" @{ usuario = "PRUEBA.recepcion"; nombre = "X"; rol = "consulta"; contrasena = "123456" } $admin }) -eq 409)
Revisar "Rol inventado: 400" ((Codigo { Post "/api/usuarios" @{ usuario = "otro.mas"; nombre = "X"; rol = "jefe"; contrasena = "123456" } $admin }) -eq 400)
Revisar "Contrasena corta: 400" ((Codigo { Post "/api/usuarios" @{ usuario = "otro.mas"; nombre = "X"; rol = "consulta"; contrasena = "123" } $admin }) -eq 400)
$lista = Invoke-RestMethod "$Api/api/usuarios" -WebSession $admin
$prueba = $lista | Where-Object { $_.usuario -eq "prueba.recepcion" }
Revisar "La lista trae al de prueba (y no trae contrasenas)" ($prueba -and -not ($lista | Get-Member -Name huellaContrasena))
# por si quedo desactivado de una corrida anterior
Invoke-RestMethod "$Api/api/usuarios/$($prueba.id)" -Method Put -ContentType "application/json" -Body (Json @{ activo = $true }) -WebSession $admin | Out-Null
Post "/api/usuarios/$($prueba.id)/contrasena" @{ contrasena = "recep123" } $admin | Out-Null

Write-Host "Permisos:"
$r = Invoke-RestMethod "$Api/api/sesion/entrar" -Method Post -ContentType "application/json" -Body (Json @{ usuario = "prueba.recepcion"; contrasena = "recep123" }) -SessionVariable recep
Revisar "Entra recepcion (rol: $($r.rol), debe cambiar contrasena: $($r.debeCambiarContrasena))" ($r.rol -eq "recepcion_empaque" -and $r.debeCambiarContrasena)
Revisar "Recepcion NO puede ver usuarios: 403" ((Codigo { Invoke-RestMethod "$Api/api/usuarios" -WebSession $recep }) -eq 403)
Revisar "Sin sesion NO puede ver usuarios: 401" ((Codigo { Invoke-RestMethod "$Api/api/usuarios" }) -eq 401)

$todos = Invoke-RestMethod "$Api/api/usuarios" -WebSession $admin
$admins = @($todos | Where-Object { $_.rol -eq "admin" -and $_.activo })
if ($admins.Count -eq 1) {
    Revisar "No deja quitar al unico admin: 409" ((Codigo { Invoke-RestMethod "$Api/api/usuarios/$($admins[0].id)" -Method Put -ContentType "application/json" -Body (Json @{ rol = "consulta" }) -WebSession $admin }) -eq 409)
}

Invoke-RestMethod "$Api/api/usuarios/$($prueba.id)" -Method Put -ContentType "application/json" -Body (Json @{ activo = $false }) -WebSession $admin | Out-Null
Revisar "Al desactivarlo, su sesion abierta se cierra sola: 401" ((Codigo { Invoke-RestMethod "$Api/api/sesion" -WebSession $recep }) -eq 401)

Post "/api/sesion/salir" @{} $admin | Out-Null
Revisar "Salir: la cookie ya no sirve (401)" ((Codigo { Invoke-RestMethod "$Api/api/sesion" -WebSession $admin }) -eq 401)

Write-Host ""
Write-Host "$bien bien, $mal con falla"
if ($yo.debeCambiarContrasena) { Write-Host "La contrasena del admin ahora es: $NuevaAdmin" -ForegroundColor Yellow }
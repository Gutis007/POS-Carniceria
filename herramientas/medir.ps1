<#
Paso 12 (CLAUDE.md, sección 13): mide el arranque (RNF-03, meta 30 s) y la respuesta (RNF-01, meta 1 s)
de la App publicada, sobre una carpeta de datos de volumen (herramientas/PosPrincesa.Medicion).

Versión 2 (D-110): la venta se captura con F3 (búsqueda) y la ventana de cantidad; sin báscula configurada.

Uso, en PowerShell, en la computadora que se quiere medir:
    powershell -ExecutionPolicy Bypass -File medir.ps1 -App <ruta a PosPrincesa.App.exe> -Datos <carpeta de datos> [-Nucleos 2] [-Repeticiones 3]

- No envía nada a internet: solo abre la App, la maneja con la automatización de Windows y escribe
  un archivo CSV junto a este guion.
- -Nucleos limita la App a ese número de núcleos para parecerse a un equipo más modesto.
- Cada tiempo incluye la espera del guion para ver el cambio en pantalla (de 50 a 100 ms aprox.),
  así que el tiempo real es igual o menor.
- No toques el teclado ni el ratón mientras corre: el guion escribe en la App.
#>
param(
    [Parameter(Mandatory)] [string]$App,
    [Parameter(Mandatory)] [string]$Datos,
    [int]$Nucleos = 0,
    [int]$Repeticiones = 3
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
$AE = [System.Windows.Automation.AutomationElement]
$CT = [System.Windows.Automation.ControlType]
$resultados = New-Object System.Collections.Generic.List[object]
$script:p = $null

function Nombre($n) { New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $n) }
function Id($n) { New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $n) }

function Iniciar {
    $script:p = Start-Process $App -ArgumentList "--carpetaDatos=$Datos" -PassThru
    if ($Nucleos -gt 0) { $script:p.ProcessorAffinity = [IntPtr][long]((1 -shl $Nucleos) - 1) }
}
function Ventana {
    $c = New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $script:p.Id)
    $AE::RootElement.FindFirst('Children', $c)
}
function Terminar { if ($script:p -and -not $script:p.HasExited) { Stop-Process $script:p -Confirm:$false; $script:p.WaitForExit() } }

# Espera hasta que aparezca un elemento (por nombre o por condición) y devuelve los milisegundos.
function EsperarElemento($condicion, [System.Diagnostics.Stopwatch]$reloj, [int]$limite = 60000) {
    while ($reloj.ElapsedMilliseconds -lt $limite) {
        $v = Ventana
        if ($v -and $v.FindFirst('Descendants', $condicion)) { return $reloj.ElapsedMilliseconds }
        Start-Sleep -Milliseconds 25
    }
    throw "No apareció a tiempo: $($condicion.Value)"
}
function EsperarCambio($condicion, [string]$antes, [System.Diagnostics.Stopwatch]$reloj, [int]$limite = 60000) {
    while ($reloj.ElapsedMilliseconds -lt $limite) {
        $e = (Ventana).FindFirst('Descendants', $condicion)
        if ($e -and $e.Current.Name -and $e.Current.Name -ne $antes) { return $reloj.ElapsedMilliseconds }
        Start-Sleep -Milliseconds 25
    }
    throw "No cambió a tiempo: $($condicion.Value)"
}
function Texto($condicion) { $e = (Ventana).FindFirst('Descendants', $condicion); if ($e) { $e.Current.Name } else { '' } }
function Pulsar($nombre) {
    $c = New-Object System.Windows.Automation.AndCondition((Nombre $nombre),
        (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $CT::Button)))
    for ($i = 0; $i -lt 200; $i++) { $b = (Ventana).FindFirst('Descendants', $c); if ($b) { break }; Start-Sleep -Milliseconds 50 }
    if (-not $b) { throw "No encontré el botón '$nombre'" }
    $b.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Teclas($t) { (Ventana).SetFocus(); [System.Windows.Forms.SendKeys]::SendWait($t) }
function Renglones { $l = (Ventana).FindFirst('Descendants', (Nombre 'Renglones de la venta')); $l.FindAll('Children', (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $CT::ListItem))).Count }
function Anotar($medicion, $ms, $metaMs) {
    $resultados.Add([pscustomobject]@{ Medicion = $medicion; Milisegundos = [int]$ms; Meta = $metaMs; Cumple = $(if ($ms -le $metaMs) { 'Sí' } else { 'NO' }) })
    Write-Host ("{0,-48} {1,7} ms  (meta {2} ms)" -f $medicion, [int]$ms, $metaMs)
}
# D-95: el usuario se elige en la lista desplegable "Usuario".
function Entrar($usuario, $pin) {
    $lista = (Ventana).FindFirst('Descendants', (New-Object System.Windows.Automation.AndCondition((Nombre 'Usuario'),
        (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $CT::ComboBox)))))
    $lista.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Start-Sleep -Milliseconds 300
    $item = $null
    foreach ($e in $lista.FindAll('Descendants', (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $CT::ListItem)))) {
        if ($e.FindFirst('Descendants', (Nombre $usuario))) { $item = $e; break }
    }
    if (-not $item) { throw "No encontré al usuario '$usuario' en la lista" }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $lista.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
    Start-Sleep -Milliseconds 300
    foreach ($d in $pin.ToCharArray()) { Pulsar ([string]$d) }
}

try {
    # 1. Arranque: hasta ver "Iniciar sesión" (RNF-03 pide Inicio en 30 s; se mide hasta Inicio en el paso 2).
    for ($i = 1; $i -le $Repeticiones; $i++) {
        $reloj = [System.Diagnostics.Stopwatch]::StartNew()
        Iniciar
        $ms = EsperarElemento (Nombre 'Iniciar sesión') $reloj
        Anotar "Arranque hasta 'Iniciar sesión' ($i)" $ms 30000
        if ($i -lt $Repeticiones) { Terminar; Start-Sleep -Seconds 2 }
    }

    # 2. Ana entra (tiene turno abierto) y aparece Inicio.
    Entrar 'Ana' '1111'
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    Pulsar 'Entrar'
    Anotar 'Entrar hasta ver Inicio' (EsperarElemento (Nombre 'Buscar cliente o folio') $reloj) 30000

    # 3. Ventas: abrir, tres renglones con el teclado, cobrar en efectivo.
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    Pulsar 'Ventas'
    Anotar 'Abrir Ventas' (EsperarElemento (Nombre 'Renglones de la venta') $reloj) 1000
    Start-Sleep -Milliseconds 800
    # D-110 (versión 2): F3 abre la búsqueda; Enter elige y abre la ventana de cantidad; Enter agrega.
    foreach ($r in @(@('Res 01', '1.25'), @('Cerdo 02', '0.5'), @('Salchichonería 04', '2'))) {
        $reloj = [System.Diagnostics.Stopwatch]::StartNew()
        Teclas '{F3}'
        Anotar "F3 hasta ver la búsqueda ($($r[0]))" (EsperarElemento (Nombre 'Buscar producto por nombre o categoría') $reloj) 1000
        Start-Sleep -Milliseconds 300
        Teclas $r[0]; Start-Sleep -Milliseconds 300
        $reloj = [System.Diagnostics.Stopwatch]::StartNew()
        Teclas '{ENTER}'
        Anotar "Elegir hasta ver la ventana de cantidad ($($r[0]))" (EsperarElemento (Nombre 'Cantidad') $reloj) 1000
        Start-Sleep -Milliseconds 300
        Teclas $r[1]; Start-Sleep -Milliseconds 300
        $antes = Renglones
        $reloj = [System.Diagnostics.Stopwatch]::StartNew()
        Teclas '{ENTER}'
        while ((Renglones) -le $antes -and $reloj.ElapsedMilliseconds -lt 10000) { Start-Sleep -Milliseconds 25 }
        Anotar "Agregar renglón ($($r[0]))" $reloj.ElapsedMilliseconds 1000
        Start-Sleep -Milliseconds 400
    }
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    Teclas '{F12}'
    Anotar 'F12 hasta ver la ventana Cobrar' (EsperarElemento (Nombre 'TOTAL A COBRAR') $reloj) 1000
    Start-Sleep -Milliseconds 500
    Teclas '1000'; Start-Sleep -Milliseconds 300
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    Teclas '{ENTER}'
    Anotar 'Cobrar hasta ver "Venta cobrada"' (EsperarElemento (Nombre '✓ Venta cobrada') $reloj) 1000
    Start-Sleep -Milliseconds 500
    Teclas '{ENTER}'; Start-Sleep -Seconds 1
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    Teclas '{F2}'
    Anotar 'F2 hasta ver la ventana Cliente' (EsperarElemento (Nombre 'El precio de cada producto depende del cliente. Flechas y Enter para elegir; Esc para volver.') $reloj) 1000
    Teclas '{ESC}'
    Terminar; Start-Sleep -Seconds 2

    # 4. Reportes con dos años de datos (solo el Dueño).
    Iniciar
    $null = EsperarElemento (Nombre 'Iniciar sesión') ([System.Diagnostics.Stopwatch]::StartNew())
    Entrar 'Don Chuy' '1234'
    Pulsar 'Entrar'
    Pulsar 'Entrar sin vender'
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    Pulsar 'Reportes'
    Anotar 'Abrir Reportes (semana)' (EsperarElemento (Id 'ResumenDias') $reloj) 1000
    Start-Sleep -Milliseconds 800
    $antes = Texto (Id 'ResumenDias')
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    Pulsar 'Mes'
    Anotar 'Reportes: cambiar a Mes' (EsperarCambio (Id 'ResumenDias') $antes $reloj) 1000
    Start-Sleep -Milliseconds 800
    $antes = Texto (Id 'ResumenDias')
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    Pulsar 'Periodo anterior'
    Anotar 'Reportes: mes anterior completo' (EsperarCambio (Id 'ResumenDias') $antes $reloj) 1000
    Start-Sleep -Milliseconds 800
    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    Pulsar 'Pestaña Cortes de caja'
    Anotar 'Reportes: pestaña Cortes (mes)' (EsperarCambio (Id 'CortesTotal') '' $reloj) 1000
}
finally {
    Terminar
    $archivo = Join-Path $PSScriptRoot ("medicion-{0}-{1}.csv" -f $env:COMPUTERNAME, (Get-Date -Format 'yyyy-MM-dd_HHmm'))
    $resultados | Export-Csv -Path $archivo -NoTypeInformation -Encoding UTF8
    Write-Host "`nResultados guardados en $archivo"
}

# Opens MainForm, operates it, and saves PNG images of the window.
# Run with Windows PowerShell 5.1 (.NET Framework).
param(
    [string]$ExePath = "src/HelloForms/bin/Release/net48/HelloForms.exe",
    [string]$OutDir = "screenshots"
)
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()
[System.Windows.Forms.Application]::SetCompatibleTextRenderingDefault($false)
[void][System.Reflection.Assembly]::LoadFrom((Resolve-Path $ExePath).Path)
New-Item -ItemType Directory -Force $OutDir | Out-Null
$out = (Resolve-Path $OutDir).Path

function Save-Window($form, $name) {
    [System.Windows.Forms.Application]::DoEvents()
    $bmp = New-Object System.Drawing.Bitmap $form.Width, $form.Height
    $rect = New-Object System.Drawing.Rectangle 0, 0, $form.Width, $form.Height
    $form.DrawToBitmap($bmp, $rect)
    $bmp.Save((Join-Path $out $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

$form = New-Object HelloForms.MainForm
$form.Show()
Save-Window $form "01-start.png"

$form.Controls["nameTextBox"].Text = "Claude"
$form.Controls["greetButton"].PerformClick()
Save-Window $form "02-greeted.png"
$form.Close()

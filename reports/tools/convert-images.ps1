# Converts lab screenshots (PNG) to JPEG for the reports, so the .docx files stay small.
# Output: reports/tools/.cache/labN/<name>.jpg (gitignored).
Add-Type -AssemblyName System.Drawing
$root = Resolve-Path "$PSScriptRoot\..\.."
$codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
$params = New-Object System.Drawing.Imaging.EncoderParameters 1
$params.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), 85L
foreach ($i in 1..6) {
    $src = Join-Path $root "lab$i\screenshots"
    $dst = Join-Path $PSScriptRoot ".cache\lab$i"
    New-Item -ItemType Directory -Force $dst | Out-Null
    Get-ChildItem $src -Filter *.png | ForEach-Object {
        $out = Join-Path $dst ($_.BaseName + '.jpg')
        if ((Test-Path $out) -and ((Get-Item $out).LastWriteTime -gt $_.LastWriteTime)) { return }
        $img = [System.Drawing.Image]::FromFile($_.FullName)
        $bmp = New-Object System.Drawing.Bitmap $img.Width, $img.Height
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.Clear([System.Drawing.Color]::White)
        $g.DrawImage($img, 0, 0, $img.Width, $img.Height)
        $bmp.Save($out, $codec, $params)
        $g.Dispose(); $bmp.Dispose(); $img.Dispose()
    }
}
"done"

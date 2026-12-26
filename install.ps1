$ErrorActionPreference='Stop'
$base=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\PromptStudio'
$dir=Join-Path $base 'Lixu24'
$v23=Join-Path $base 'Lixu23\Lixu.exe'
$v22=Join-Path $base 'Lixu22\Lixu.exe'
$v21=Join-Path $base 'Lixu21\Lixu.exe'
$v2=Join-Path $base 'Lixu2\Lixu.exe'
$old=Join-Path $base 'PromptStudio.exe'
$app=Join-Path $dir 'Lixu.exe'
$lnk=Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) '提示词优化器.lnk'
$ws=New-Object -ComObject WScript.Shell
$exists=Test-Path -LiteralPath $lnk
if($exists -and $ws.CreateShortcut($lnk).TargetPath -notin @($old,$v2,$v21,$v22,$v23,$app)){throw 'Unrelated shortcut exists.'}
if((Test-Path -LiteralPath $app) -and (Get-Item -LiteralPath $app).VersionInfo.ProductName -ne '理序 Prompt Studio'){throw 'Unrelated target.'}
if(-not (Test-Path -LiteralPath $dir)){New-Item -ItemType Directory -Path $dir -Force | Out-Null}
foreach($p in @($base,$dir)){
 if((Get-Item -LiteralPath $p).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Choose a regular application directory.'}
}
$files=@('Lixu.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','WebView2-LICENSE.txt','WebView2-NOTICE.txt')
foreach($n in $files){
 $from=Join-Path $PSScriptRoot "bin\$n"
 $to=Join-Path $dir $n
 if((Test-Path -LiteralPath $to) -and ((Get-Item -LiteralPath $to).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'File is a link.'}
 Copy-Item -LiteralPath $from -Destination $to -Force
 if((Get-FileHash -LiteralPath $from).Hash -ne (Get-FileHash -LiteralPath $to).Hash){throw "Copy check failed $n"}
}
$p=Start-Process -FilePath $app -WorkingDirectory $dir -ArgumentList '--check-startup' -PassThru -WindowStyle Hidden
if(-not $p.WaitForExit(70000)){throw 'Startup check timed out. Existing link remains unchanged.'}
if($p.ExitCode -ne 0){throw "Startup check failed $($p.ExitCode). Check Codex sign-in. Existing link remains unchanged."}
$backup=Join-Path $base 'Lixu-1.lnk'
if($exists -and ($ws.CreateShortcut($lnk).TargetPath -eq $old) -and -not (Test-Path -LiteralPath $backup)){Copy-Item -LiteralPath $lnk -Destination $backup}
$v2Backup=Join-Path $base 'Lixu-2.0.lnk'
if($exists -and ($ws.CreateShortcut($lnk).TargetPath -eq $v2) -and -not (Test-Path -LiteralPath $v2Backup)){Copy-Item -LiteralPath $lnk -Destination $v2Backup}
$prev=Join-Path $base 'Lixu-2.1.lnk'
if($exists -and $ws.CreateShortcut($lnk).TargetPath -eq $v21 -and !(Test-Path -LiteralPath $prev)){Copy-Item -LiteralPath $lnk -Destination $prev}
$v22Backup=Join-Path $base 'Lixu-2.2.lnk'
if($exists -and $ws.CreateShortcut($lnk).TargetPath -eq $v22 -and !(Test-Path -LiteralPath $v22Backup)){Copy-Item -LiteralPath $lnk -Destination $v22Backup}
$v23Backup=Join-Path $base 'Lixu-2.3.lnk'
if($exists -and $ws.CreateShortcut($lnk).TargetPath -eq $v23 -and !(Test-Path -LiteralPath $v23Backup)){Copy-Item -LiteralPath $lnk -Destination $v23Backup}
$shortcut=$ws.CreateShortcut($lnk)
$shortcut.TargetPath=$app
$shortcut.WorkingDirectory=$dir
$shortcut.Arguments=''
$shortcut.IconLocation=$app+',0'
$shortcut.Description='理序 2.4 · 把口述需求变成可执行的提示词'
$shortcut.WindowStyle=1
$shortcut.Save()
$check=$ws.CreateShortcut($lnk)
if($check.TargetPath -ne $app -or $check.Arguments -or $check.WorkingDirectory -ne $dir){throw 'Link readback failed'}
[PSCustomObject]@{Shortcut=$lnk;Target=$check.TargetPath;VerifiedFiles=$files.Count;Startup=$p.ExitCode;PreviousLink=(Test-Path -LiteralPath $backup)} | Format-List

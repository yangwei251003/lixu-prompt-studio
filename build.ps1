param([switch]$Bench)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$pkg=Join-Path $HOME '.nuget/packages/microsoft.web.webview2/1.0.4314.35'
$lib=Join-Path $pkg 'lib/net462'
if(!(Test-Path -LiteralPath $lib)){
    $pkg=Join-Path $PSScriptRoot '.packages/WebView2.1.0.4314.35'
    $lib=Join-Path $pkg 'lib/net462'
    if(!(Test-Path -LiteralPath $lib)){
        New-Item -ItemType Directory -Path (Split-Path -Parent $pkg) -Force | Out-Null
        $zip="$pkg.zip"
        Invoke-WebRequest -Uri 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.4314.35/microsoft.web.webview2.1.0.4314.35.nupkg' -OutFile $zip
        if((Get-FileHash -LiteralPath $zip).Hash -ne '90778DEB1B77E36292828B4B5833C9255C27533F40E0DDD55891AE718944EDC4'){throw 'WebView2 checksum mismatch'}
        Expand-Archive -LiteralPath $zip -DestinationPath $pkg
    }
}
$bin=if($Bench){'test-bin'}else{'bin'}
New-Item -ItemType Directory -Path $bin -Force | Out-Null
foreach($name in @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll')){
    Copy-Item -LiteralPath (Join-Path $lib $name) -Destination $bin -Force
}
Copy-Item -LiteralPath "$pkg/runtimes/win-x64/native/WebView2Loader.dll" -Destination $bin -Force
Copy-Item -LiteralPath "$pkg/LICENSE.txt" -Destination "$bin/WebView2-LICENSE.txt" -Force
Copy-Item -LiteralPath "$pkg/NOTICE.txt" -Destination "$bin/WebView2-NOTICE.txt" -Force
$flags=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/langversion:5','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll',"/r:$bin\Microsoft.Web.WebView2.Core.dll","/r:$bin\Microsoft.Web.WebView2.WinForms.dll",'/win32manifest:Studio.manifest','/resource:cases.json,cases.json','/resource:editor.txt,editor.txt','/resource:response.schema.json,response.schema.json')
$fw="$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319"
if(!(Test-Path -LiteralPath 'Lixu.ico')){
    & "$fw/csc.exe" /nologo "/lib:$fw/WPF" /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Xml.Linq.dll /out:IconMaker.exe IconMaker.cs
    if($LASTEXITCODE -ne 0){throw 'Cannot compile icon maker'}
    ./IconMaker.exe
}
$flags+='/win32icon:Lixu.ico'
foreach($n in @('index.html','style.css','app.js','crane.svg','mark.svg','samples.js')){$flags+="/resource:web\$n,$n"}
if($Bench){$flags+=@('/target:exe','/define:BENCH',"/out:$bin\LixuCheck.exe")}else{$flags+=@('/target:winexe',"/out:$bin\Lixu.exe")}
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" @flags Models.cs Codex.cs Stream.cs Host.cs Checks.cs
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}

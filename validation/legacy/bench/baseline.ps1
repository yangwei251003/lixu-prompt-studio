$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$orig=Get-Content -LiteralPath ./Codex.cs -Raw -Encoding UTF8
$patched=$orig.Replace('exec --ignore-user-config','exec -m gpt-6.3-astra --ignore-user-config').Replace('stdout=p.StandardOutput.ReadToEndAsync()','stdout=Baseline.Read(p.StandardOutput)').Replace('string cli=CheckLogin(cancel);','string cli=CheckLogin(cancel); Baseline.Mark("login");').Replace('var result=Run(cli,args','Baseline.Mark("spawn"); var result=Run(cli,args').Replace('return Parse(result);','Baseline.Mark("exit"); var d=Parse(result); Baseline.Mark("parsed");return d;')
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'Codex.instrumented.cs'),$patched)
$f="$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319"
& "$f/csc.exe" /nologo /optimize+ /codepage:65001 /langversion:5 /platform:x64 "/lib:$f/WPF" /r:System.Web.Extensions.dll /r:System.Security.dll /r:WindowsBase.dll /r:PresentationFramework.dll /r:PresentationCore.dll /r:System.Xaml.dll /r:System.Drawing.dll /resource:editor.txt,editor.txt /resource:response.schema.json,response.schema.json /resource:cases.json,cases.json /resource:Main.xaml,Main.xaml /resource:Mark.xaml,Mark.xaml /target:exe /main:Baseline /out:bench\Base.exe Models.cs bench\Codex.instrumented.cs Desktop.cs Workspace.cs bench\Baseline.cs
if($LASTEXITCODE -ne 0){throw 'baseline compile error'}

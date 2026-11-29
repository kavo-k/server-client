$ErrorActionPreference='Stop'
$workspace=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$client=Join-Path $workspace 'outputs\FreaklandMiniClient'
$java=Join-Path $client 'runtime\jdk-21.0.11+10\bin'
$cp=([IO.File]::ReadAllText((Join-Path $workspace 'work\client-profile\classpath.txt'))).Trim()
$cp+=';'+(Join-Path $client 'engine\libraries\net\fabricmc\sponge-mixin\0.15.2+mixin.0.8.7\sponge-mixin-0.15.2+mixin.0.8.7.jar')
$cp+=';'+(Join-Path $client 'engine\libraries\com\mojang\authlib\6.0.54\authlib-6.0.54.jar')
$cp+=';'+(Join-Path $client 'engine\libraries\io\netty\netty-buffer\4.1.97.Final\netty-buffer-4.1.97.Final.jar')
$cp+=';'+(Join-Path $client 'engine\libraries\io\netty\netty-common\4.1.97.Final\netty-common-4.1.97.Final.jar')
$classes=Join-Path $PSScriptRoot 'classes'
[IO.Directory]::CreateDirectory($classes)|Out-Null
$sources=Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter '*.java' -Recurse | ForEach-Object {$_.FullName}
& (Join-Path $java 'javac.exe') -proc:none -encoding UTF-8 --release 21 -cp $cp -d $classes @sources
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
Copy-Item -Path (Join-Path $PSScriptRoot 'resources\*') -Destination $classes -Recurse -Force
$target=Join-Path $workspace 'outputs\andrey-status-1.0.0.jar'
& (Join-Path $java 'jar.exe') --create --file $target -C $classes .
if($LASTEXITCODE -ne 0){throw 'JAR build failed'}
Write-Output $target

param(
  [string]$Sdk=$env:ANDROID_HOME,
  [string]$Tools="$Sdk/build-tools/35.0.0",
  [string]$Platform="$Sdk/platforms/android-35/android.jar",
  [string]$Aar="$PSScriptRoot/build/core-0.1.6.aar",
  [string]$Jdk=$env:JAVA_HOME,
  [string]$Key="$PSScriptRoot/build/dev.p12"
)
$ErrorActionPreference='Stop'
$build="$PSScriptRoot/build"
New-Item -ItemType Directory -Force $build | Out-Null
if(!(Test-Path -LiteralPath $Aar)){
    Invoke-WebRequest 'https://repo.maven.apache.org/maven2/io/github/tdlib-android/core/0.1.6/core-0.1.6.aar' -OutFile $Aar
}
if((Get-FileHash $Aar).Hash -ne '07457BD11B30A084AF6EBDA954A5D1DFB954DAD8F24E9B3CF23E9A31AB57333A'){throw 'TDLib checksum mismatch'}
$out="$build/$([guid]::NewGuid().ToString('N').Substring(0,8))"
New-Item -ItemType Directory -Force "$out/classes","$out/dex","$out/td" | Out-Null
[IO.Compression.ZipFile]::ExtractToDirectory($Aar,"$out/td")
function Invoke-BuildTool($toolPath) {
    & $toolPath @args
    if($LASTEXITCODE -ne 0){throw "Build failed at $toolPath"}
}
$java="$Jdk/bin/java.exe"
$td="$out/td/classes.jar"
Invoke-BuildTool "$Tools/aapt2.exe" compile --dir "$PSScriptRoot/res" -o "$out/res.zip"
Invoke-BuildTool "$Tools/aapt2.exe" link -I $Platform --manifest "$PSScriptRoot/AndroidManifest.xml" --java $out -o "$out/base.apk" "$out/res.zip"
$src=(Get-ChildItem "$PSScriptRoot/src/*.java").FullName
Invoke-BuildTool "$Jdk/bin/javac.exe" -encoding UTF-8 -source 8 -target 8 '-Xlint:-options' -classpath "$Platform;$td" -d "$out/classes" "$out/app/avto/poll/R.java" @src
Invoke-BuildTool "$Jdk/bin/jar.exe" cf "$out/app.jar" -C "$out/classes" .
Invoke-BuildTool $java -Xmx1500m -cp "$Tools/lib/d8.jar" com.android.tools.r8.D8 --min-api 26 --release --lib $Platform --output "$out/dex" "$out/app.jar" $td
$zip=[IO.Compression.ZipFile]::Open("$out/base.apk",'Update')
try {
  foreach($file in Get-ChildItem "$out/dex/*.dex"){
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$file.Name)|Out-Null
  }
  foreach($abi in 'arm64-v8a','armeabi-v7a','x86_64','x86'){
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,"$out/td/jni/$abi/libtdjni.so","lib/$abi/libtdjni.so")|Out-Null
  }
} finally {$zip.Dispose()}
Invoke-BuildTool "$Tools/zipalign.exe" '-f' 4 "$out/base.apk" "$out/aligned.apk"
if(!$env:AVTO_SIGN_PASS){
    if(!(Test-Path "$Key.local")){
        if(Test-Path $Key){throw 'Set AVTO_SIGN_PASS for the existing key'}
        [IO.File]::WriteAllText("$Key.local",[guid]::NewGuid().ToString('N'))
    }
    $env:AVTO_SIGN_PASS=[IO.File]::ReadAllText("$Key.local")
}
if(!(Test-Path $Key)){
  Invoke-BuildTool "$Jdk/bin/keytool.exe" -genkeypair -storetype PKCS12 -keystore $Key '-storepass:env' AVTO_SIGN_PASS -alias avto -dname "CN=AVTO Opross" -keyalg RSA -keysize 3072 -validity 10000
}
Invoke-BuildTool $java -jar "$Tools/lib/apksigner.jar" sign --ks $Key --ks-pass env:AVTO_SIGN_PASS --out "$build/Practice.apk" "$out/aligned.apk"
Invoke-BuildTool $java -jar "$Tools/lib/apksigner.jar" verify --verbose --print-certs "$build/Practice.apk"
Get-FileHash "$build/Practice.apk"

@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "compiler=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%compiler%" (
    echo Slate needs Windows with .NET Framework 4.8.
    goto failed
)
if not exist "bin\" mkdir "bin"
"%compiler%" /nologo /noconfig /nostdlib+ /r:mscorlib.dll /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /codepage:65001 /optimize+ /platform:x86 /target:winexe /win32icon:Slate.ico /win32manifest:Slate.manifest /resource:Sample.txt,Apple /out:bin\Slate.exe *.cs
if errorlevel 1 goto failed
echo Built bin\Slate.exe
popd
exit /b 0

:failed
popd
exit /b 1

@echo off
chcp 65001
setlocal enabledelayedexpansion


REM 定义要搜索的目录
set "searchPath=D:\LocalNugetFeed"

REM 遍历指定目录中的所有目录
for /d %%i in ("%searchPath%\tgateway.*") do (
    echo.
    echo Deleting directory: %%i
    rd /s /q "%%i"
)




set "folder=%~dp0"

for /f "delims=" %%i in ('dir /ad /b /s "%folder%" ^| findstr /V /I "\\.git\\ \\node_modules\\"') do (

    set "dirname=%%~nxi"

    if /I "!dirname!"=="bin" (
        rd /s /q "%%i"
        echo 删除了名称为"bin"的文件夹：%%i
    )

    if /I "!dirname!"=="obj" (
        rd /s /q "%%i"
        echo 删除了名称为"obj"的文件夹：%%i
    )
)



rmdir /S /Q %~dp0\nupkgs
mkdir %~dp0\nupkgs

rmdir /S /Q %~dp0\GiteeReleaseZip


rmdir /S /Q %~dp0\GiteeRelease



chcp 65001

:end
endlocal

echo 删除完成！


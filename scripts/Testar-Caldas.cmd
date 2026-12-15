@echo off
setlocal
title VODKA Caldas - 0.7.3 R1 Performance 2
echo Fecha o VODKA normal antes do teste. O progresso fica separado.
echo Usa O para VODKA, B para Caldas e C para comparar.
python -I -X utf8 "%~dp0texture-trial.py"
if errorlevel 1 echo O teste falhou. Confirma o Python 3.10+ e a instalacao do VODKA.
pause

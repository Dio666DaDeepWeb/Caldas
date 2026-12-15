@echo off
setlocal
title VODKA Caldas - Preview 1
echo Fecha o VODKA normal antes do teste. O progresso fica separado.
echo Para jogar com o novo alocador escolhe B.
python -I -X utf8 "%~dp0texture-trial.py"
if errorlevel 1 echo O teste falhou. Confirma o Python 3.10+ e a instalacao do VODKA.
pause

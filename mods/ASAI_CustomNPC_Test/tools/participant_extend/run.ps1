# Start Anno 1800 and apply the participant-id extension in two stages:
#   early = extended table/access/reader bounds at process start
#   late  = the 87 creation/UI bounds after the asset load
# Any mod can then read any ParticipantID ModN (1..65534).
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
& (Join-Path $here "inject_two_stage.ps1")

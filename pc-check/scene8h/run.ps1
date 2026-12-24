# Scene 8 village entrance placed far in the haze, self-stop at the entrance, off-track cue. On the work clone: rebuild the Drive scene, then two plays (stop at the prompt / drive off the track, then keep the gas down to the entrance). Batchmode only, editor muted by TmpMute.cs. Nothing is committed or pushed.
$ErrorActionPreference = 'Continue'
$repo = 'D:\work\kataaware-direction'
$kit = "$repo\logs\scene8h"
$u = 'D:\Unity\Hub\Editor\6000.3.24f1\Editor\Unity.exe'
$out = "$kit\out"
$assets = "$repo\unity\Assets"
$base = 'c013a857c2efa03d6f8e6a23978110165874f566'
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force $out | Out-Null
New-Item -ItemType Directory -Force "$out\play-early" | Out-Null
New-Item -ItemType Directory -Force "$out\play-late" | Out-Null
$sum = "$out\summary.txt"
function Say([string]$t) { $t | Out-File -FilePath $sum -Append -Encoding utf8; Write-Host $t }

# Runs Unity once. A run that does not end within $minutes is stopped (only the process started here) and tried once more.
function Run-Unity([string[]]$unityArgs, [int]$minutes, [string]$log) {
  for ($try = 1; $try -le 2; $try++) {
    $p = Start-Process -FilePath $u -ArgumentList $unityArgs -PassThru
    if ($p.WaitForExit($minutes * 60000)) { return $p.ExitCode }
    Stop-Process -Id $p.Id -Force
    Start-Sleep -Seconds 5
    $last = ''
    if (Test-Path $log) { $last = (Get-Content $log -Tail 1) }
    Say ("  run " + $try + " did not end in " + $minutes + " min and was stopped. last log line: " + $last)
  }
  return -99
}

function Run-Tests([string]$name, [string]$filter) {
  $log = "$out\tests-$name.log"; $xml = "$out\tests-$name.xml"
  $code = Run-Unity @('-batchmode','-projectPath',"`"$repo\unity`"",'-runTests','-testPlatform','EditMode','-testFilter',"`"$filter`"",'-testResults',"`"$xml`"",'-logFile',"`"$log`"") 20 $log
  Say ("tests exit " + $code)
  $cs = @()
  if (Test-Path $log) { $cs = Select-String -Path $log -Pattern 'error CS' | Select-Object -ExpandProperty Line -Unique }
  Say ("error CS lines: " + (($cs | Measure-Object).Count))
  $cs | Select-Object -First 30 | ForEach-Object { Say ("  " + $_) }
  if (Test-Path $log) { Say ("mute lines: " + ((Select-String -Path $log -Pattern 'TmpMute: audioMasterMute=True' | Measure-Object).Count)) }
  if (Test-Path $xml) {
    $head = Select-String -Path $xml -Pattern '<test-run ' | Select-Object -First 1
    if ($head) { Say ("  " + ($head.Line -replace '^(.{0,300}).*$', '$1')) }
    [xml]$x = Get-Content $xml -Encoding UTF8
    $x.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object {
      Say ("FAILED " + $_.fullname)
      $m = $_.failure.message.InnerText; if ($m) { Say ("  " + ($m -replace "`r?`n", ' / ')) }
    }
  } else { Say 'tests.xml was not written' }
  return (($cs | Measure-Object).Count)
}

Set-Location $repo
if (Get-Process -Name Unity -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like '*kataaware-direction*' }) { Say 'A Unity editor already has this clone open. Stop.'; exit 9 }
# The commit under test arrives by git (the work branch), fetched before this script starts. The files of the kit are read from $kit, outside the tracked tree.
git cat-file -e ($base + '^{commit}') 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { Say ('!! the commit under test is not in this clone: ' + $base); exit 8 }

git checkout -f --detach $base 2>&1 | Out-Null
git clean -fd -- unity/Assets 2>&1 | Out-Null
Copy-Item "$kit\tools\TmpMute.cs" "$assets\Editor\TmpMute.cs" -Force
Say ("== " + (git log -1 --format='%h %s'))
Say ("changed: " + ((git status --short -- unity/Assets) -join ' | '))
$errors = Run-Tests 'town' 'TownApproachTests;RoadBendTests;RoadSkewTests;ManualDriveTests;DriveWorldBendTests;DriveWorldVeerTests;DriveOncomingTests;PullOverTests;ArrivalClockTests;DriveRouteTests;RoadRingTests;SceneMemoryTests'

function Run-Play([string]$name, [string[]]$extra) {
  $dir = "$out\$name"; $log = "$out\$name-editor.log"
  $a = @('-batchmode','-projectPath',"`"$repo\unity`"",'-executeMethod','HalfAware.EditorTools.TmpDrivePlay.Go','-shots',"`"$dir`"",'-logFile',"`"$log`"") + $extra
  $code = Run-Unity $a 12 $log
  Say ("== " + $name + " exit " + $code)
  $cs2 = @()
  if (Test-Path $log) { $cs2 = Select-String -Path $log -Pattern 'error CS' | Select-Object -ExpandProperty Line -Unique }
  Say ("error CS lines: " + (($cs2 | Measure-Object).Count))
  $cs2 | Select-Object -First 20 | ForEach-Object { Say ("  " + $_) }
  if (Test-Path $log) { Say ("mute lines: " + ((Select-String -Path $log -Pattern 'TmpMute: audioMasterMute=True' | Measure-Object).Count)) }
  $pngs = Get-ChildItem $dir -Filter *.png -ErrorAction SilentlyContinue
  Say ("pictures: " + (($pngs | Measure-Object).Count) + " distinct: " + (($pngs | Get-FileHash -Algorithm MD5 | Select-Object -ExpandProperty Hash -Unique | Measure-Object).Count))
  if (Test-Path "$dir\play.log") {
    Say ("-- " + $name + " play.log (lines that are not samples) --")
    Get-Content "$dir\play.log" -Encoding UTF8 | Where-Object { $_ -notmatch ' t=\d+\.\d+   fade ' } | ForEach-Object { Say $_ }
  }
}

if ($errors -eq 0) {
  # rebuild the Drive scene in this clone so that the entrance holder exists and is wired. The scene is not committed.
  Copy-Item "$kit\tools\TmpBuildDrive.cs" "$assets\Editor\TmpBuildDrive.cs" -Force
  $blog = "$out\build-editor.log"
  $code = Run-Unity @('-batchmode','-projectPath',"`"$repo\unity`"",'-executeMethod','HalfAware.EditorTools.TmpBuildDrive.Go','-logFile',"`"$blog`"") 30 $blog
  Say ("build exit " + $code)
  if (Test-Path $blog) {
    $bcs = Select-String -Path $blog -Pattern 'error CS' | Select-Object -ExpandProperty Line -Unique
    Say ("build error CS lines: " + (($bcs | Measure-Object).Count))
    $bcs | Select-Object -First 20 | ForEach-Object { Say ("  " + $_) }
    Select-String -Path $blog -Pattern 'TmpBuildDrive:|Exception' -Encoding UTF8 | Select-Object -First 30 | ForEach-Object { Say ("  " + $_.Line) }
  }
  Say ("scene changed: " + ((git status --short -- unity/Assets/Scenes) -join ' | '))
  if ($code -eq 0) {
    Copy-Item "$kit\tools\TmpDrivePlay.cs" "$assets\Editor\TmpDrivePlay.cs" -Force
    Copy-Item "$kit\tools\TmpDriveRunner.cs" "$assets\Scripts\TmpDriveRunner.cs" -Force
    Run-Play 'play-early' @()
    Run-Play 'play-late' @('-late')
  } else { Say 'build failed. play was skipped' }
} else { Say 'compile errors. build and play were skipped' }

# cleanup: throwaway scripts and the overlaid files out, working tree back to the commit as it is in git
git checkout -f --detach $base 2>&1 | Out-Null
git clean -fd -- unity/Assets 2>&1 | Out-Null
Say ("status after cleanup: " + ((git status --short) -join ' | '))

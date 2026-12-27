# Scene 4 on the work clone. Checks the look back of people who walk out while conversations flow. The saved scene has no LooksBack parts, so the throwaway tool adds them in memory before play (the scene is not saved). Pass 1: the line of the look back flows while the person walks. Pass 2: the line waits until the person arrives. Batchmode only, editor muted by TmpMute.cs. Nothing is committed or pushed.
$ErrorActionPreference = 'Continue'
$repo = 'D:\work\kataaware-direction'
$kit = "$repo\logs\s417c"
$u = 'D:\Unity\Hub\Editor\6000.3.24f1\Editor\Unity.exe'
$out = "$kit\out"
$assets = "$repo\unity\Assets"
$base = 'b8ea090c0afb78cc2eaf40b468b30452c15e7f48'
$other = 'a27fcb4692368c9ee02ec9bb1c707da8a3707ceb'
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force $out | Out-Null
foreach ($d in 'walk','door') { New-Item -ItemType Directory -Force "$out\$d" | Out-Null }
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
  $code = Run-Unity @('-batchmode','-projectPath',"`"$repo\unity`"",'-runTests','-testPlatform','EditMode','-testFilter',"`"$filter`"",'-testResults',"`"$xml`"",'-logFile',"`"$log`"") 25 $log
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

# Plays one scene with a throwaway runner and writes what came out.
function Run-Play([string]$name, [string]$method, [string[]]$extra, [int]$minutes) {
  $dir = "$out\$name"; $log = "$out\$name-editor.log"
  $a = @('-batchmode','-projectPath',"`"$repo\unity`"",'-executeMethod',$method,'-shots',"`"$dir`"",'-logFile',"`"$log`"") + $extra
  $code = Run-Unity $a $minutes $log
  Say ("$name exit " + $code)
  $cs = @()
  if (Test-Path $log) { $cs = Select-String -Path $log -Pattern 'error CS' | Select-Object -ExpandProperty Line -Unique }
  Say ("$name error CS lines: " + (($cs | Measure-Object).Count))
  $cs | Select-Object -First 20 | ForEach-Object { Say ("  " + $_) }
  if (Test-Path $log) { Say ("$name mute lines: " + ((Select-String -Path $log -Pattern 'TmpMute: audioMasterMute=True' | Measure-Object).Count)) }
  if (Test-Path $log) { Select-String -Path $log -Pattern '^TmpTallyPlay: ' -Encoding UTF8 | Select-Object -ExpandProperty Line -Unique | Select-Object -First 6 | ForEach-Object { Say ("  " + $_) } }
  Say ("$name pictures: " + ((Get-ChildItem $dir -Filter *.png -ErrorAction SilentlyContinue | Measure-Object).Count))
  if (Test-Path "$dir\play.log") {
    Say ("$name play.log lines: " + ((Get-Content "$dir\play.log" | Measure-Object).Count))
    Select-String -Path "$dir\play.log" -Pattern '!!' -Encoding UTF8 | Select-Object -First 30 | ForEach-Object { Say ("  " + $_.Line) }
  } else { Say "$name play.log was not written" }
}

Set-Location $repo
if (Get-Process -Name Unity -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like '*kataaware-direction*' }) { Say 'A Unity editor already has this clone open. Stop.'; exit 9 }
git fetch origin main claude/project-thread-7pe785 2>&1 | Out-Null
git cat-file -e ($base + '^{commit}') 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { Say ('!! the commit to check is not in this clone: ' + $base); exit 8 }

function Use-Commit([string]$hash) {
  git checkout -f --detach $hash 2>&1 | Out-Null
  git clean -fd -- unity/Assets 2>&1 | Out-Null
  Copy-Item "$kit\tools\TmpMute.cs" "$assets\Editor\TmpMute.cs" -Force
  Say ("== " + (git log -1 --format='%h %s'))
}
function Add-Tools {
  Copy-Item "$kit\tools\TmpTallyPlay.cs" "$assets\Editor\TmpTallyPlay.cs" -Force
  Copy-Item "$kit\tools\TmpTallyRunner.cs" "$assets\Scripts\TmpTallyRunner.cs" -Force
}

git cat-file -e ($other + '^{commit}') 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { Say ('!! the commit to compare is not in this clone: ' + $other); exit 8 }

Use-Commit $base
$errors = Run-Tests 'flow' 'DiveOverhearTests;DiveEntryTests;DivePinsTests;HandInHandTests'
if ($errors -eq 0) {
  Add-Tools
  Run-Play 'walk' 'HalfAware.EditorTools.TmpTallyPlay.Go' @('-mode','flowk') 15
  Use-Commit $other
  Add-Tools
  Run-Play 'door' 'HalfAware.EditorTools.TmpTallyPlay.Go' @('-mode','flowk') 15
} else { Say 'compile errors. the play was skipped' }

# cleanup: throwaway scripts out, working tree back to the commit as it is in git
git checkout -f --detach $base 2>&1 | Out-Null
git clean -fd -- unity/Assets 2>&1 | Out-Null
Say ("status after cleanup: " + ((git status --short) -join ' | '))
Say ("scene diff after cleanup: " + ((git status --short -- unity/Assets/Scenes) -join ' | '))

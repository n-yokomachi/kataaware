# Scene 2 signs read from three distances, the refused chip, and the scene 6 name timing. Base: the commit that goes to main. Batchmode only, editor muted by TmpMute.cs. Nothing is committed or pushed.
$ErrorActionPreference = 'Continue'
$repo = 'D:\work\kataaware-direction'
$kit = "$repo\logs\s418a"
$u = 'D:\Unity\Hub\Editor\6000.3.24f1\Editor\Unity.exe'
$out = "$kit\out"
$assets = "$repo\unity\Assets"
$base = '449eeed82d76667ca0a3953597c1e1ff69a55497'
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force $out | Out-Null
foreach ($d in 'sale','signs085','signs120','signs240','garden') { New-Item -ItemType Directory -Force "$out\$d" | Out-Null }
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

git checkout -f --detach $base 2>&1 | Out-Null
git clean -fd -- unity/Assets 2>&1 | Out-Null
Copy-Item "$kit\tools\TmpMute.cs" "$assets\Editor\TmpMute.cs" -Force
Say ("== " + (git log -1 --format='%h %s'))
Say ("changed: " + ((git status --short -- unity/Assets) -join ' | '))

$errors = Run-Tests 'fixes' 'MarketSaleTests;ChipPickTests;AlleyPlateTests;GazeTests;ListLayoutTests;GardenMemoryTests'
if ($errors -eq 0) {
  Copy-Item "$kit\tools\TmpAlleyPlay.cs" "$assets\Editor\TmpAlleyPlay.cs" -Force
  Copy-Item "$kit\tools\TmpAlleyRunner.cs" "$assets\Scripts\TmpAlleyRunner.cs" -Force
  Copy-Item "$kit\tools\TmpGardenPlay.cs" "$assets\Editor\TmpGardenPlay.cs" -Force
  Copy-Item "$kit\tools\TmpGardenRunner.cs" "$assets\Scripts\TmpGardenRunner.cs" -Force
  # The alley scene copy under Assets/Models/generated/alley is reused when it is newer than the scene and the builders. Otherwise it is built again (up to 40 min).
  Run-Play 'signs120' 'HalfAware.EditorTools.TmpAlleyPlay.Go' @('-mode','signs','-far','1.2') 40
  if (Test-Path "$out\signs120-editor.log") { Select-String -Path "$out\signs120-editor.log" -Pattern 'TmpAlleyPlay:' | Select-Object -First 6 | ForEach-Object { Say ("  " + $_.Line) } }
  Run-Play 'signs085' 'HalfAware.EditorTools.TmpAlleyPlay.Go' @('-mode','signs','-far','0.85') 15
  Run-Play 'signs240' 'HalfAware.EditorTools.TmpAlleyPlay.Go' @('-mode','signs','-far','2.4') 15
  Run-Play 'sale' 'HalfAware.EditorTools.TmpAlleyPlay.Go' @('-mode','sale') 15
  Run-Play 'garden' 'HalfAware.EditorTools.TmpGardenPlay.Go' @() 10
} else { Say 'compile errors. the plays were skipped' }

# cleanup: throwaway scripts out, working tree back to the commit as it is in git
git checkout -f --detach $base 2>&1 | Out-Null
git clean -fd -- unity/Assets 2>&1 | Out-Null
Say ("status after cleanup: " + ((git status --short) -join ' | '))
Say "kit s418a finished"

# The click icon of the prompt with a dark backing: make it with the tool, then show the prompt in front of the bright street signs. Base: main plus the tool change. Batchmode only, editor muted by TmpMute.cs. Nothing is committed or pushed.
$ErrorActionPreference = 'Continue'
$repo = 'D:\work\kataaware-direction'
$kit = "$repo\logs\s420b"
$u = 'D:\Unity\Hub\Editor\6000.3.24f1\Editor\Unity.exe'
$out = "$kit\out"
$assets = "$repo\unity\Assets"
$base = 'ae5466bf8cd542aa620c5342559a6a732debea07'
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force $out | Out-Null
foreach ($d in 'signs','made') { New-Item -ItemType Directory -Force "$out\$d" | Out-Null }
$sum = "$out\summary.txt"
function Say([string]$t) { $t | Out-File -FilePath $sum -Append -Encoding utf8; Write-Host $t }

# Writes every Unity.exe on this PC (id, start time, project) so that before and after can be compared. Read only: nothing is stopped here.
function List-Unity([string]$when) {
  $all = @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue)
  Say ("unity processes " + $when + ": " + $all.Count)
  foreach ($q in $all) {
    $proj = ''
    if ($q.CommandLine -match '(?i)-projectpath\s+"?([^"]+?)"?(\s+-|$)') { $proj = $Matches[1] }
    $kind = 'editor'
    if ($q.CommandLine -match '(?i)-batchmode') { $kind = 'batchmode' }
    if ($q.CommandLine -match '(?i)AssetImportWorker') { $kind = 'import worker' }
    Say ("  id " + $q.ProcessId + " parent " + $q.ParentProcessId + " started " + $q.CreationDate.ToString('HH:mm:ss') + " " + $kind + " " + $proj)
  }
}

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
List-Unity 'before'
if (Get-Process -Name Unity -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like '*kataaware-direction*' }) { Say 'A Unity editor already has this clone open. Stop.'; exit 9 }
git fetch origin claude/project-thread-7pe785 2>&1 | Out-Null
git cat-file -e ($base + '^{commit}') 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { Say ('!! the commit to check is not in this clone: ' + $base); exit 8 }

git checkout -f --detach $base 2>&1 | Out-Null
git clean -fd -- unity/Assets 2>&1 | Out-Null
Copy-Item "$kit\tools\TmpMute.cs" "$assets\Editor\TmpMute.cs" -Force
Say ("== " + (git log -1 --format='%h %s'))
Say ("changed: " + ((git status --short -- unity/Assets) -join ' | '))

# 1. make the icon with the tool. The two files it writes are copied out before the cleanup puts the tree back.
$mlog = "$out\make-editor.log"
$code = Run-Unity @('-batchmode','-projectPath',"`"$repo\unity`"",'-executeMethod','HalfAware.EditorTools.ClickIcon.Make','-quit','-logFile',"`"$mlog`"") 25 $mlog
Say ("make exit " + $code)
if (Test-Path $mlog) {
  Say ("make error CS lines: " + ((Select-String -Path $mlog -Pattern 'error CS' | Measure-Object).Count))
  Select-String -Path $mlog -Pattern 'error CS' | Select-Object -First 20 | ForEach-Object { Say ("  " + $_.Line) }
  Select-String -Path $mlog -Pattern 'Textures/Hud/MouseLeft.png' -Encoding UTF8 | Select-Object -First 2 | ForEach-Object { Say ("  " + $_.Line) }
}
Say ("after make: " + ((git status --short -- unity/Assets) -join ' | '))
foreach ($f in 'Textures\Hud\MouseLeft.png','Textures\Hud\MouseLeft.png.meta','Resources\Sprite Assets\MouseLeft.asset','Resources\Sprite Assets\MouseLeft.asset.meta') {
  if (Test-Path "$assets\$f") { Copy-Item "$assets\$f" "$out\made\" -Force } else { Say ("!! missing after make: " + $f) }
}

# 2. tests on the made icon, then the prompt in front of each street sign
$errors = Run-Tests 'icon' 'PromptFormatTests;MarkupTests'
if ($errors -eq 0) {
  Copy-Item "$kit\tools\TmpAlleyPlay.cs" "$assets\Editor\TmpAlleyPlay.cs" -Force
  Copy-Item "$kit\tools\TmpAlleyRunner.cs" "$assets\Scripts\TmpAlleyRunner.cs" -Force
  # The alley scene copy under Assets/Models/generated/alley is reused when it is newer than the scene and the builders. Otherwise it is built again (up to 40 min).
  Run-Play 'signs' 'HalfAware.EditorTools.TmpAlleyPlay.Go' @('-mode','signs') 45
  if (Test-Path "$out\signs-editor.log") { Select-String -Path "$out\signs-editor.log" -Pattern 'TmpAlleyPlay:' | Select-Object -First 6 | ForEach-Object { Say ("  " + $_.Line) } }
} else { Say 'compile errors. the play was skipped' }

# cleanup: throwaway scripts out, working tree back to the commit as it is in git
git checkout -f --detach $base 2>&1 | Out-Null
git clean -fd -- unity/Assets 2>&1 | Out-Null
Say ("status after cleanup: " + ((git status --short) -join ' | '))
List-Unity 'after'
Say "kit s420b finished"

Add-Type -AssemblyName System.Speech
$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
$synth.Rate = 0

$basePath = "f:\LaptopTesterPro\src\LaptopTesterPro.UI\Assets"
if (!(Test-Path $basePath)) { New-Item -ItemType Directory -Path $basePath }

$synth.SetOutputToWaveFile("$basePath\test_left.wav")
$synth.Speak("Left Speaker.")

$synth.SetOutputToWaveFile("$basePath\test_right.wav")
$synth.Speak("Right Speaker.")

$synth.SetOutputToWaveFile("$basePath\test_both.wav")
$synth.Speak("Stereo Sound.")

$synth.Dispose()

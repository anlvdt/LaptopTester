Add-Type -AssemblyName System.Speech
$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
$synth.Rate = 0

$basePath = "f:\LaptopTesterPro\src\LaptopTesterPro.UI\Assets"
if (!(Test-Path $basePath)) { New-Item -ItemType Directory -Path $basePath }

# Repeat text to ensure it lasts > 5 seconds
$leftText = "Left Speaker. Testing Left Speaker. Left Channel Check. Left Speaker. Testing Left Speaker. Left Channel Check."
$rightText = "Right Speaker. Testing Right Speaker. Right Channel Check. Right Speaker. Testing Right Speaker. Right Channel Check."
$stereoText = "Stereo Sound. Testing Stereo Sound. Audio Check. Stereo Sound. Testing Stereo Sound. Audio Check."

$synth.SetOutputToWaveFile("$basePath\test_left.wav")
$synth.Speak($leftText)

$synth.SetOutputToWaveFile("$basePath\test_right.wav")
$synth.Speak($rightText)

$synth.SetOutputToWaveFile("$basePath\test_both.wav")
$synth.Speak($stereoText)

$synth.Dispose()

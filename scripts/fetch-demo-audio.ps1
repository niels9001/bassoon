<#
.SYNOPSIS
Downloads the Zune sample's demo audio and checks every file against a pinned SHA256.

.DESCRIPTION
The demo library in Assets/DemoLibrary/manifest.json is fictional: the artist, album and track
names and the art were made up for this sample. Its recordings are CC0 works by the creators
listed in Assets/DemoLibrary/ATTRIBUTION.md.

The script downloads each recording from a pinned URL, checks its size and SHA256, and stores it
under -Destination with the file name the app expects. Files that are already present and match
are skipped, so the script is safe to run again. Audio is never written into the repository.

With -TagInto, the script also writes a tagged copy of the library for music players that read
tags and folder art: <Artist>\<Album>\<nn> <Title>.mp3 with a folder.jpg per album and the cover
embedded in each file. Only this mode needs ffmpeg.

.PARAMETER Destination
Folder the app reads demo audio from. Default: %LOCALAPPDATA%\ReactorZune\DemoAudio.

.PARAMETER TagInto
Optional folder that receives a tagged copy of the library.

.PARAMETER Ffmpeg
ffmpeg executable used by -TagInto. Default: ffmpeg on PATH.

.PARAMETER Force
Download every file again, even when a matching copy is already present.

.EXAMPLE
pwsh scripts/fetch-demo-audio.ps1

.EXAMPLE
pwsh scripts/fetch-demo-audio.ps1 -TagInto "$HOME\Music\Zune demo library"
#>
[CmdletBinding()]
param(
    [string] $Destination = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'ReactorZune\DemoAudio'),
    [string] $TagInto,
    [string] $Ffmpeg = 'ffmpeg',
    [switch] $Force
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

if ($PSVersionTable.PSEdition -ne 'Core') {
    # Windows PowerShell 5.1 does not offer TLS 1.2 by default.
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
}

# One row per demo track: the file name the app expects, then the pinned source.
# Sources and licences are listed in Assets/DemoLibrary/ATTRIBUTION.md.
$Tracks = @(
    @{ File = 'opal-relay-pearl-signal-01.mp3'; Bytes = 10273048; Sha256 = '3D02EF9B41AE9A82727F833CAA8F45175EE3294B0ABF9452420DE90CF969F010'
       Url = 'https://archive.org/download/LoyaltyFreakMusicROBOTDANCE2017113032423755/Loyalty_Freak_Music_-_01_-_Everyone_is_so_alive.mp3' }
    @{ File = 'opal-relay-pearl-signal-02.mp3'; Bytes = 8930354; Sha256 = 'F1ADDA54B8ED9564781D5CB93BCA93E10CFADC4CAB2BC71A49200C7BFF557F32'
       Url = 'https://archive.org/download/LoyaltyFreakMusicROBOTDANCE2017113032423755/Loyalty_Freak_Music_-_02_-_High_Technologic_Beat_Explosion.mp3' }
    @{ File = 'opal-relay-ribbonlight-01.mp3'; Bytes = 7152983; Sha256 = '06C6AE83D6A2530B1313AF7D6FF58A69B7FB043549E2BBAD6C3682B2773FD8A1'
       Url = 'https://archive.org/download/LoyaltyFreakMusicROBOTDANCE2017113032423755/Loyalty_Freak_Music_-_03_-_After_Party.mp3' }
    @{ File = 'opal-relay-ribbonlight-02.mp3'; Bytes = 8890648; Sha256 = 'B4CC19EBD9103961BC14A1A0A651F1310720B757F40265A98E4B762BCFF97B7F'
       Url = 'https://archive.org/download/LoyaltyFreakMusicROBOTDANCE2017113032423755/Loyalty_Freak_Music_-_04_-_It_feels_good_to_be_alive_too.mp3' }
    @{ File = 'saltwater-cinema-kerosene-summer-01.mp3'; Bytes = 6930227; Sha256 = '6CBAB12CEA374EFBDD2D274478B1972F7997CAE15165C318E1D052F5EE25D31C'
       Url = 'https://archive.org/download/loyalty-freak-music-chill-for-real/Loyalty%20Freak%20Music%20-%20CHILL%20FOR%20REAL%20%21%20-%2001%20Where%20I%27m%20High.mp3' }
    @{ File = 'saltwater-cinema-kerosene-summer-02.mp3'; Bytes = 5952264; Sha256 = 'C46645EA14E70F71D6502FE59B4E3122CD677C867CA179AC1EA95A623580B259'
       Url = 'https://archive.org/download/loyalty-freak-music-chill-for-real/Loyalty%20Freak%20Music%20-%20CHILL%20FOR%20REAL%20%21%20-%2002%20Happy%20Sadie.mp3' }
    @{ File = 'saltwater-cinema-taillights-in-fog-01.mp3'; Bytes = 8608021; Sha256 = '39EAC9DC53C729218B0BF3501165CA1AD48E6B831EC2A084351E5F3AD1AB3677'
       Url = 'https://archive.org/download/loyalty-freak-music-chill-for-real/Loyalty%20Freak%20Music%20-%20CHILL%20FOR%20REAL%20%21%20-%2004%20They%20are%20looking%20into%20my%20soul%20and%20their%20eyes%20are%20vibrating%2C%20a%20lot.mp3' }
    @{ File = 'saltwater-cinema-taillights-in-fog-02.mp3'; Bytes = 7369535; Sha256 = '45967A67FAD2BCE9176222CE4FD4462B1BDF7F3BBEED44431C2844C2B69AEBD9'
       Url = 'https://archive.org/download/loyalty-freak-music-chill-for-real/Loyalty%20Freak%20Music%20-%20CHILL%20FOR%20REAL%20%21%20-%2005%20Soft%20as%20a%20dry%20pillow.mp3' }
    @{ File = 'glasswing-atlas-low-tide-hymns-01.mp3'; Bytes = 7415127; Sha256 = 'C83D138661A2094875F2FA0148A1B0A96072BAC0000AD8F6458EEAE5A4FD8663'
       Url = 'https://archive.org/download/LoyaltyFreakMusic-minimalAmbientBounce/Loyalty_Freak_Music_-_01_-_Once_more_with_you.mp3' }
    @{ File = 'glasswing-atlas-low-tide-hymns-02.mp3'; Bytes = 7799650; Sha256 = '8778D1E095AB7C6793D10CE9BBE1D9783C9EC6D558F11302CED2202B2C039A0C'
       Url = 'https://archive.org/download/LoyaltyFreakMusic-minimalAmbientBounce/Loyalty_Freak_Music_-_02_-_One_Cool_Minute.mp3' }
    @{ File = 'glasswing-atlas-frost-letters-01.mp3'; Bytes = 9401478; Sha256 = 'A3E6B08A02D80171762662C1185E5C58347C24DD35542E98AEEE65FC7FE98E82'
       Url = 'https://archive.org/download/LoyaltyFreakMusic-minimalAmbientBounce/Loyalty_Freak_Music_-_04_-_Static_Shoes.mp3' }
    @{ File = 'glasswing-atlas-frost-letters-02.mp3'; Bytes = 6925070; Sha256 = 'F8E952F66F31B0AB7BD34AFDF2B04AC47E2842438D87E2001F878A7E973568CE'
       Url = 'https://archive.org/download/LoyaltyFreakMusic-minimalAmbientBounce/Loyalty_Freak_Music_-_07_-_No_Cadillac.mp3' }
    @{ File = 'hushwire-trio-mid-century-blue-01.mp3'; Bytes = 8978357; Sha256 = 'B39A38DE8D0AA67C9540A20AEBDA0B2C0C0BD0500633BBB42FC2E15084609869'
       Url = 'https://archive.org/download/LoyaltyFreakMusicTOCHILLANDSTAYAWAKE20170923132621469/Loyalty_Freak_Music_-_03_-_Chillin_with_a_drink_at_the_club.mp3' }
    @{ File = 'hushwire-trio-mid-century-blue-02.mp3'; Bytes = 9538422; Sha256 = 'EA390E17B9A5852FA4873CC112DBEC33386400FD70C0739211C313FA5DB0BC40'
       Url = 'https://archive.org/download/LoyaltyFreakMusicTOCHILLANDSTAYAWAKE20170923132621469/Loyalty_Freak_Music_-_05_-_Traveling_in_your_mind.mp3' }
    @{ File = 'hushwire-trio-amber-after-hours-01.mp3'; Bytes = 9540533; Sha256 = 'D8D96C3FC02D68F30E31AF66E67B3735A4DC8EDA11453E10369F6D472281211C'
       Url = 'https://archive.org/download/LoyaltyFreakMusicTOCHILLANDSTAYAWAKE20170923132621469/Loyalty_Freak_Music_-_06_-_People_are_spinning.mp3' }
    @{ File = 'hushwire-trio-amber-after-hours-02.mp3'; Bytes = 9042096; Sha256 = '2879F7B1ADD4E78BD123B9D6AD16F08175BA0AFCEE74052D2E1D605B96F16275'
       Url = 'https://archive.org/download/LoyaltyFreakMusicTOCHILLANDSTAYAWAKE20170923132621469/Loyalty_Freak_Music_-_07_-_Monarch_of_the_street.mp3' }
    @{ File = 'paper-radiator-rain-on-the-attic-01.mp3'; Bytes = 7943135; Sha256 = '9E76DDA9A88011BB2B32417F8AC7D691159567C4FC5A86A8F84619D4A499DC90'
       Url = 'https://archive.org/download/LoyaltyFreakMusicMELODIESWITHABEAT2018030251947223/Loyalty_Freak_Music_-_03_-_Love_Him.mp3' }
    @{ File = 'paper-radiator-rain-on-the-attic-02.mp3'; Bytes = 10526123; Sha256 = 'FF0FAB6846810F7A6AFA415F643E8573E2542A483629D44E7C3B5CE92B2A4433'
       Url = 'https://archive.org/download/LoyaltyFreakMusicMELODIESWITHABEAT2018030251947223/Loyalty_Freak_Music_-_06_-_Softly.mp3' }
    @{ File = 'paper-radiator-morning-blinds-01.mp3'; Bytes = 8103004; Sha256 = '442F3DD8F24BC7AB3B7E22C7A7A505FB78451D45384BA8BACD8F742BE9A467E5'
       Url = 'https://archive.org/download/LoyaltyFreakMusicMELODIESWITHABEAT2018030251947223/Loyalty_Freak_Music_-_07_-_Sweet_Me.mp3' }
    @{ File = 'paper-radiator-morning-blinds-02.mp3'; Bytes = 9022514; Sha256 = 'F3FCAB47F1E66577AE7D92D6899A42B0535880DEB681FE6BE912A8F6CF773462'
       Url = 'https://archive.org/download/LoyaltyFreakMusicMELODIESWITHABEAT2018030251947223/Loyalty_Freak_Music_-_14_-_Sweet_They.mp3' }
    @{ File = 'cedar-porch-society-pinewood-sunrise-01.mp3'; Bytes = 8397749; Sha256 = 'B6E80F2DFFBA95A83AD25205D7600A029E747D18BAD2D9E1D1557A6C45EEFF85'
       Url = 'https://archive.org/download/Komikuitstimeforadventure/Komiku_-_04_-_Barque_sur_le_lac.mp3' }
    @{ File = 'cedar-porch-society-pinewood-sunrise-02.mp3'; Bytes = 8889896; Sha256 = 'A03D4AAB6FE6DB18DB46FA8803BEC5FD7751C55D08B470EBBAA344D5C42E84FD'
       Url = 'https://archive.org/download/Komikuitstimeforadventure/Komiku_-_07_-_La_montagne.mp3' }
    @{ File = 'cedar-porch-society-wildflowers-and-compasses-01.mp3'; Bytes = 8599414; Sha256 = '9A3E40D9A0E5ECAEE396B75DFD9C2B268FF3802919377D91A35FA9FD6B0C0FAF'
       Url = 'https://archive.org/download/Komikuitstimeforadventure/Komiku_-_13_-_Bleu.mp3' }
    @{ File = 'cedar-porch-society-wildflowers-and-compasses-02.mp3'; Bytes = 8576427; Sha256 = '58C54871DCCF90B81D98493EA90E90DD54D5C56CAD353BE487285743648D7CDE'
       Url = 'https://archive.org/download/Komikuitstimeforadventure/Komiku_-_14_-_Un_coin_loin_du_monde.mp3' }
    @{ File = 'linen-keys-felt-and-hammer-01.mp3'; Bytes = 7847216; Sha256 = '6412A52127EF4C16B6CF7E4ABC134BA3FBDB7419E542690135D5DEF80C09CFB4'
       Url = 'https://archive.org/download/The_Open_Goldberg_Variations-11823/Kimiko_Ishizaka_-_01_-_Aria.mp3' }
    @{ File = 'linen-keys-felt-and-hammer-02.mp3'; Bytes = 6639088; Sha256 = '55FF3C983E1119DAD18C13BF5BD57BCF7962816C3CCD2D5FB0062E3C0C1020DC'
       Url = 'https://archive.org/download/The_Open_Goldberg_Variations-11823/Kimiko_Ishizaka_-_14_-_Variatio_13_a_2_Clav.mp3' }
    @{ File = 'linen-keys-northern-windows-01.mp3'; Bytes = 5218468; Sha256 = '714504A51BFE180BEFD574D261FF02DFBFF07AA5BEBECBDAC9F36D4684A5214B'
       Url = 'https://archive.org/download/The_Open_Goldberg_Variations-11823/Kimiko_Ishizaka_-_17_-_Variatio_16_a_1_Clav_Ouverture.mp3' }
    @{ File = 'linen-keys-northern-windows-02.mp3'; Bytes = 4372683; Sha256 = '712A061DB35FB721D2A8747A114D564B53A3D88F0902D81169E7CF354FE72E8E'
       Url = 'https://archive.org/download/The_Open_Goldberg_Variations-11823/Kimiko_Ishizaka_-_25_-_Variatio_24_a_1_Clav_Canone_allOttava.mp3' }
    @{ File = '22-palms-sunset-grid-01.mp3'; Bytes = 10000664; Sha256 = '63401973FC8D58EE33485C6E044DB92ACA26BC2DEC2A053A7FD8FB534AE4D3AB'
       Url = 'https://archive.org/download/SoftAndFuriousTheMerfolkIShouldTurnToBe/Soft%20and%20Furious%20-%20The%20Merfolk%20I%20Should%20Turn%20To%20Be%20-%2001%20Clash%20under%20the%20Big%20Bridge.mp3' }
    @{ File = '22-palms-sunset-grid-02.mp3'; Bytes = 8047750; Sha256 = '5263D7D118EED9481EAB15890072E1667FB62CBDF7546D0CE0770A9097E45E79'
       Url = 'https://archive.org/download/SoftAndFuriousTheMerfolkIShouldTurnToBe/Soft%20and%20Furious%20-%20The%20Merfolk%20I%20Should%20Turn%20To%20Be%20-%2002%20You%27re%20no%20good%20but%20I%20love%20you.mp3' }
    @{ File = '22-palms-midnight-pool-01.mp3'; Bytes = 13159391; Sha256 = '3E253BB49B2515203E5DDE5C902995C158C0B9E7ECDC8EFEBABAAB797B96B3E6'
       Url = 'https://archive.org/download/SoftAndFuriousTheMerfolkIShouldTurnToBe/Soft%20and%20Furious%20-%20The%20Merfolk%20I%20Should%20Turn%20To%20Be%20-%2004%20Saint%20Wave.mp3' }
    @{ File = '22-palms-midnight-pool-02.mp3'; Bytes = 8456305; Sha256 = 'B089882AA011BD8E7A5F889BE1FAF4BE51F15EF1489D99F8C54EC0513B580BC1'
       Url = 'https://archive.org/download/SoftAndFuriousTheMerfolkIShouldTurnToBe/Soft%20and%20Furious%20-%20The%20Merfolk%20I%20Should%20Turn%20To%20Be%20-%2005%20Through%20the%20water%20and%20rain.mp3' }
    @{ File = 'lighthouse-weather-beacon-season-01.mp3'; Bytes = 8050279; Sha256 = '1C66CF8D72631738B3240520F70AC7FF56770A8FADDBCAA3EA837793015D2270'
       Url = 'https://archive.org/download/komiku-a-tale-is-never-forgotten/Komiku%20-%20A%20Tale%20is%20never%20forgotten%20-%2001%20The%20main%20reason%20we%20are%20here.mp3' }
    @{ File = 'lighthouse-weather-beacon-season-02.mp3'; Bytes = 10966589; Sha256 = '3B1DCDCD5A97033366628115839849560D513AE0E0146EED1A6732C5B986C6CC'
       Url = 'https://archive.org/download/komiku-a-tale-is-never-forgotten/Komiku%20-%20A%20Tale%20is%20never%20forgotten%20-%2004%20Walk%20in%20the%20forest.mp3' }
    @{ File = 'lighthouse-weather-braided-rivers-01.mp3'; Bytes = 10818213; Sha256 = '3C642A823B3E82A3637CD78ABFFD3F20D02068E612211EE7E008CF705D8416D0'
       Url = 'https://archive.org/download/komiku-a-tale-is-never-forgotten/Komiku%20-%20A%20Tale%20is%20never%20forgotten%20-%2013%20A%20big%20boss%20fight%20for%20the%20road.mp3' }
    @{ File = 'lighthouse-weather-braided-rivers-02.mp3'; Bytes = 7566491; Sha256 = 'C44E3EB74E2871B888627432BF0DCD4763B6E3BD51BF1BED7892B084C87919F2'
       Url = 'https://archive.org/download/komiku-a-tale-is-never-forgotten/Komiku%20-%20A%20Tale%20is%20never%20forgotten%20-%2014%20The%20main%20reason%20we%20cry%20so%20much.mp3' }
    @{ File = 'sequin-avenue-burgundy-and-gold-01.mp3'; Bytes = 8270460; Sha256 = 'F2E292355467EC181878561175CD1C48C03DAFF931C3D4F82674392F8674CBFC'
       Url = 'https://archive.org/download/LoyaltyFreakMusic-INSTRUMENTALRBBEATSTOSINGORRAPON/Loyalty_Freak_Music_-_06_-_Talk_to_me.mp3' }
    @{ File = 'sequin-avenue-burgundy-and-gold-02.mp3'; Bytes = 8571390; Sha256 = 'B73E1102888AB5DD4E994258D49792AAD4703F4DD4E50BC2C7D1555D80C4F321'
       Url = 'https://archive.org/download/LoyaltyFreakMusic-INSTRUMENTALRBBEATSTOSINGORRAPON/Loyalty_Freak_Music_-_08_-_I_care.mp3' }
    @{ File = 'sequin-avenue-sunray-strut-01.mp3'; Bytes = 8079243; Sha256 = '63C91B3B1E1AA611DC7661683D232F7831B313620B44FDF34DF4BA2BAFFD2810'
       Url = 'https://archive.org/download/LoyaltyFreakMusic-INSTRUMENTALRBBEATSTOSINGORRAPON/Loyalty_Freak_Music_-_10_-_Slow_Pogo.mp3' }
    @{ File = 'sequin-avenue-sunray-strut-02.mp3'; Bytes = 7684272; Sha256 = 'CB2009CA1AAFB54456267E8A6B6ABD690C7A343C664932C161BB76BBFFFEF873'
       Url = 'https://archive.org/download/LoyaltyFreakMusic-INSTRUMENTALRBBEATSTOSINGORRAPON/Loyalty_Freak_Music_-_12_-_Enby.mp3' }
)

$LibraryRoot = Join-Path (Split-Path -Parent $PSScriptRoot) 'Assets\DemoLibrary'
$ManifestPath = Join-Path $LibraryRoot 'manifest.json'

function Test-PinnedFile([string] $Path, [hashtable] $Track) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return $false }
    if ((Get-Item -LiteralPath $Path).Length -ne $Track.Bytes) { return $false }
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -eq $Track.Sha256
}

function Get-SafeName([string] $Name) {
    $invalid = [IO.Path]::GetInvalidFileNameChars()
    $chars = $Name.ToCharArray() | ForEach-Object { if ($invalid -contains $_) { '_' } else { $_ } }
    return (-join $chars).Trim().TrimEnd('.')
}

# The manifest and the pinned table must describe the same files.
$manifest = Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$manifestFiles = @($manifest.artists | ForEach-Object { $_.albums } | ForEach-Object { $_.tracks } | ForEach-Object { $_.audio })
$pinnedFiles = @($Tracks | ForEach-Object { $_.File })
$drift = @(Compare-Object -ReferenceObject $manifestFiles -DifferenceObject $pinnedFiles)
if ($drift.Count -gt 0) {
    throw "manifest.json and the pinned table disagree: $(($drift | ForEach-Object { $_.InputObject }) -join ', ')"
}

New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$failed = New-Object System.Collections.Generic.List[string]
$downloaded = 0
$index = 0
foreach ($track in $Tracks) {
    $index++
    $target = Join-Path $Destination $track.File
    $label = '[{0,2}/{1}] {2}' -f $index, $Tracks.Count, $track.File
    if (-not $Force -and (Test-PinnedFile $target $track)) {
        Write-Host "$label  already present"
        continue
    }

    $partial = "$target.part"
    $ok = $false
    for ($attempt = 1; $attempt -le 3 -and -not $ok; $attempt++) {
        try {
            Invoke-WebRequest -Uri $track.Url -OutFile $partial -UseBasicParsing -TimeoutSec 600
            if (Test-PinnedFile $partial $track) {
                Move-Item -LiteralPath $partial -Destination $target -Force
                $ok = $true
            }
            else {
                Write-Warning "$label  size or SHA256 does not match the pinned value (attempt $attempt of 3)"
            }
        }
        catch {
            Write-Warning "$label  $($_.Exception.Message) (attempt $attempt of 3)"
        }
        if (-not $ok) {
            Remove-Item -LiteralPath $partial -Force -ErrorAction SilentlyContinue
            if ($attempt -lt 3) { Start-Sleep -Seconds (3 * $attempt) }
        }
    }

    if ($ok) {
        $downloaded++
        Write-Host "$label  downloaded and verified"
    }
    else {
        $failed.Add($track.File)
    }
}

if ($failed.Count -gt 0) {
    Write-Error "$($failed.Count) file(s) could not be downloaded and verified: $($failed -join ', ')" -ErrorAction Continue
    exit 1
}

Write-Host ''
Write-Host "Demo audio is ready in $Destination ($downloaded downloaded, $($Tracks.Count - $downloaded) already present)."

if ($TagInto) {
    $ffmpegCommand = Get-Command $Ffmpeg -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $ffmpegCommand) {
        throw "-TagInto needs ffmpeg. Install it (for example: winget install Gyan.FFmpeg) or pass -Ffmpeg <path>."
    }

    $written = 0
    foreach ($artist in $manifest.artists) {
        foreach ($album in $artist.albums) {
            $albumFolder = Join-Path (Join-Path $TagInto (Get-SafeName $artist.name)) (Get-SafeName $album.title)
            New-Item -ItemType Directory -Force -Path $albumFolder | Out-Null
            $cover = Join-Path $LibraryRoot $album.cover
            Copy-Item -LiteralPath $cover -Destination (Join-Path $albumFolder 'folder.jpg') -Force

            $trackCount = @($album.tracks).Count
            foreach ($track in $album.tracks) {
                $source = Join-Path $Destination $track.audio
                $output = Join-Path $albumFolder ('{0:00} {1}.mp3' -f [int]$track.number, (Get-SafeName $track.title))
                $staging = "$output.tagging.mp3"
                $ffmpegArgs = @(
                    '-hide_banner', '-loglevel', 'error', '-y',
                    '-i', $source, '-i', $cover,
                    '-map', '0:a:0', '-map', '1:0', '-c', 'copy',
                    '-map_metadata', '-1', '-id3v2_version', '3',
                    '-metadata', "title=$($track.title)",
                    '-metadata', "artist=$($artist.name)",
                    '-metadata', "album_artist=$($artist.name)",
                    '-metadata', "album=$($album.title)",
                    '-metadata', "track=$($track.number)/$trackCount",
                    '-metadata', "date=$($album.year)",
                    '-metadata', "genre=$($artist.genre)",
                    '-metadata:s:v', 'title=Album cover',
                    '-metadata:s:v', 'comment=Cover (front)',
                    '-disposition:v', 'attached_pic',
                    $staging)
                & $ffmpegCommand.Source @ffmpegArgs
                if ($LASTEXITCODE -ne 0) {
                    Remove-Item -LiteralPath $staging -Force -ErrorAction SilentlyContinue
                    throw "ffmpeg could not tag $($track.audio)."
                }
                Move-Item -LiteralPath $staging -Destination $output -Force
                $written++
            }
        }
    }

    Write-Host "Wrote a tagged copy of $written tracks to $TagInto."
}

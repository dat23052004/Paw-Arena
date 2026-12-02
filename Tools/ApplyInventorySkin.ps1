param(
    [string[]]$PrefabPaths = @(
        'Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab',
        'Assets/_Project/Prefabs/UI/PawArenaUI/Window_Inventory.prefab'
    )
)

$ErrorActionPreference = 'Stop'

$spriteGuids = @{
    MainPanel = '5b6777aba10a2ee09a39debcf7d84040'
    DetailPanel = 'e949989df5e2c370b88cc2325c55af72'
    TabBar = '7bcdff7b33e9522058504bf804416fd2'
    SelectedTab = '39c6bd4170a0f340204f90324bfcc2e0'
    Close = '2ff230e5d959b5b60ebeddf0311e9892'
    Search = '11469fa94f0d0e1263e7a177b0d9986f'
    Action = '0e11af04bdb50c3c56325d4c2f6ead45'
    DetailRow = 'cc53040d4e71194f81547efa7172bb5a'
    ScrollTrack = '5d35885b5d7c3110e260b96bf62ba4dc'
    ScrollThumb = '5c9b7449a19232bc37d4ced9e3cba1ff'
    CardCommon = 'dda14beb3091b567f238ce46557ccd83'
    CardUncommon = 'c46e909b413a91afea6172dea73fc988'
    CardRare = '4aa59b00645103e63e3c859beb45c72d'
    CardEpic = '2eb9dd0a25d332e0734943c5533e5ebe'
    CardLegendary = '98bcfd8e47ae10be6ea58464e30138e0'
    BadgeCommon = '6b91ae10fbd4883624dc9d7b1f1f4dc7'
    BadgeUncommon = '64ebb6414024d1a6bea6ae4a88c0f89f'
    BadgeRare = '234cce5b029c982791470808a7495b4d'
    BadgeEpic = '641feabcb7b72f48bb9b85ff521d3326'
    BadgeLegendary = '04ee593efb12e1e86ef76c9b1d11ac56'
}

$imageMap = @{
    InventoryList = @{ Guid = $spriteGuids.MainPanel; Type = 1 }
    InventoryDetail = @{ Guid = $spriteGuids.DetailPanel; Type = 1 }
    InventoryTabBar = @{ Guid = $spriteGuids.TabBar; Type = 1 }
    InventorySearchPanel = @{ Guid = $spriteGuids.Search; Type = 1 }
    Btn_Equip = @{ Guid = $spriteGuids.Action; Type = 1 }
    Close_Inventory = @{ Guid = $spriteGuids.Close; Type = 0 }
}

function Set-SpriteReference {
    param(
        [string]$Block,
        [string]$Guid,
        [int]$Type
    )

    $Block = [regex]::Replace(
        $Block,
        '(?m)^  m_Sprite: \{fileID: .*$',
        "  m_Sprite: {fileID: 21300000, guid: $Guid, type: 3}",
        1)
    $Block = [regex]::Replace($Block, '(?m)^  m_Type: \d+$', "  m_Type: $Type", 1)
    $Block = [regex]::Replace(
        $Block,
        '(?m)^  m_Color: \{r: [^}]+\}$',
        '  m_Color: {r: 1, g: 1, b: 1, a: 1}',
        1)
    return $Block
}

function Set-InventoryViewSprites {
    param([string]$Block)

    $Block = [regex]::Replace(
        $Block,
        '(?m)^  _activeTabSprite: .*$',
        "  _activeTabSprite: {fileID: 21300000, guid: $($spriteGuids.SelectedTab), type: 3}")
    $Block = [regex]::Replace(
        $Block,
        '(?m)^  _inactiveTabSprite: .*$',
        '  _inactiveTabSprite: {fileID: 0}')
    $Block = [regex]::Replace(
        $Block,
        '(?m)^  _ownedCardSprite: .*$',
        "  _ownedCardSprite: {fileID: 21300000, guid: $($spriteGuids.CardCommon), type: 3}")
    $Block = [regex]::Replace(
        $Block,
        '(?m)^  _lockedCardSprite: .*$',
        "  _lockedCardSprite: {fileID: 21300000, guid: $($spriteGuids.CardCommon), type: 3}")

    $rarityCards = @"
  _rarityCardSprites:
  - {fileID: 21300000, guid: $($spriteGuids.CardCommon), type: 3}
  - {fileID: 21300000, guid: $($spriteGuids.CardUncommon), type: 3}
  - {fileID: 21300000, guid: $($spriteGuids.CardRare), type: 3}
  - {fileID: 21300000, guid: $($spriteGuids.CardEpic), type: 3}
  - {fileID: 21300000, guid: $($spriteGuids.CardLegendary), type: 3}
"@
    $Block = [regex]::Replace(
        $Block,
        '(?ms)^  _rarityCardSprites:\r?\n(?:  - .*\r?\n?){5}',
        $rarityCards)

    $details = @"
  _rarityBadgeSprites:
  - {fileID: 21300000, guid: $($spriteGuids.BadgeCommon), type: 3}
  - {fileID: 21300000, guid: $($spriteGuids.BadgeUncommon), type: 3}
  - {fileID: 21300000, guid: $($spriteGuids.BadgeRare), type: 3}
  - {fileID: 21300000, guid: $($spriteGuids.BadgeEpic), type: 3}
  - {fileID: 21300000, guid: $($spriteGuids.BadgeLegendary), type: 3}
  _detailRowSprite: {fileID: 21300000, guid: $($spriteGuids.DetailRow), type: 3}
  _scrollbarTrackSprite: {fileID: 21300000, guid: $($spriteGuids.ScrollTrack), type: 3}
  _scrollbarThumbSprite: {fileID: 21300000, guid: $($spriteGuids.ScrollThumb), type: 3}
"@

    if ($Block -match '(?m)^  _rarityBadgeSprites:') {
        $Block = [regex]::Replace(
            $Block,
            '(?ms)^  _rarityBadgeSprites:\r?\n(?:  - .*\r?\n?){5}  _detailRowSprite: .*\r?\n  _scrollbarTrackSprite: .*\r?\n  _scrollbarThumbSprite: .*\r?\n?',
            $details)
    }
    else {
        $Block = $Block -replace [regex]::Escape($rarityCards), ($rarityCards.TrimEnd() + "`r`n" + $details.TrimEnd() + "`r`n")
    }

    return $Block
}

foreach ($prefabPath in $PrefabPaths) {
    $text = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $prefabPath))
    $blocks = [regex]::Split($text, '(?m)(?=^--- !u!)')
    $objectNames = @{}

    foreach ($block in $blocks) {
        $idMatch = [regex]::Match($block, '(?m)^--- !u!1 &(\d+)')
        $nameMatch = [regex]::Match($block, '(?m)^  m_Name: (.+)$')
        if ($idMatch.Success -and $nameMatch.Success) {
            $objectNames[$idMatch.Groups[1].Value] = $nameMatch.Groups[1].Value.Trim()
        }
    }

    for ($index = 0; $index -lt $blocks.Length; $index++) {
        $block = $blocks[$index]
        if ($block -notmatch '(?m)^  m_GameObject: \{fileID: (\d+)\}') {
            continue
        }

        $gameObjectId = $Matches[1]
        if (-not $objectNames.ContainsKey($gameObjectId)) {
            continue
        }

        $objectName = $objectNames[$gameObjectId]
        if ($block -match 'm_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.Image') {
            if ($imageMap.ContainsKey($objectName)) {
                $entry = $imageMap[$objectName]
                $block = Set-SpriteReference -Block $block -Guid $entry.Guid -Type $entry.Type
            }
            elseif ($objectName -eq 'Close_InventoryIcon') {
                $block = [regex]::Replace($block, '(?m)^  m_Enabled: 1$', '  m_Enabled: 0', 1)
            }
        }

        if ($block -match 'm_EditorClassIdentifier: Unity.TextMeshPro::TMPro.TextMeshProUGUI' -and
            ($objectName -eq 'InventorySearchPlaceholder' -or $objectName -eq 'InventorySearchLabel')) {
            $block = [regex]::Replace($block, '(?m)^  m_text: .*$', '  m_text: Search for an item...', 1)
        }

        if ($block -match '(?m)^  _rarityCardSprites:') {
            $block = Set-InventoryViewSprites -Block $block
        }

        $blocks[$index] = $block
    }

    $updated = $blocks -join ''
    [IO.File]::WriteAllText(
        (Resolve-Path -LiteralPath $prefabPath),
        $updated,
        (New-Object Text.UTF8Encoding $false))
    Write-Output "Updated $prefabPath"
}

#requires -Version 7.3
# Exercise the same framework manifest validator used for published sites and every OCI platform.
$ErrorActionPreference = 'Stop'
$root = [IO.Directory]::CreateTempSubdirectory('docfx-search-').FullName
$site = "$root/site"
$build = @{ resource = @(@{ files = @('run-actions/**') }); globalMetadata = @{} }

function Test-SearchContract([string[]] $Missing = @()) {
    @{ build = $build } | ConvertTo-Json -Depth 6 | Set-Content "$root/docfx.json"
    $diagnostics = [Collections.Generic.List[string]]::new()
    try {
        & "$PSScriptRoot/TestRunActions.ps1" -DocfxRoot $root -SiteRoot $site -RequireFrameworkViews 2>&1 |
            ForEach-Object { $diagnostics.Add("$_") }
    } catch {
        if (!$Missing.Count -or $_.Exception.Message -ne "DocFX validation failed with $($Missing.Count) error(s).") { throw }
    }
    foreach ($path in $Missing) {
        if (!($diagnostics -match [regex]::Escape("missing non-empty '$path'."))) {
            throw "Expected a failure for '$path'. Actual diagnostics: $diagnostics"
        }
    }
}

try {
    # A single real example keeps these cases independent of the size of the consuming library.
    $example = (Get-Content "$PSScriptRoot/run-actions.manifest.json" -Raw | ConvertFrom-Json).examples[0]
    $id = $example.id
    @{ schemaVersion = 1; examples = @($example) } | ConvertTo-Json -Depth 100 | Set-Content "$root/run-actions.manifest.json"
    & "$PSScriptRoot/BuildRunActions.ps1" -ManifestPath "$root/run-actions.manifest.json" -OutputRoot "$root/run-actions"
    $template = "$root/templates/cuemon/public"
    New-Item -ItemType Directory -Path $template, "$site/public" -Force | Out-Null
    "import './run-actions.js'" | Set-Content "$template/main.js"
    'test' | Set-Content "$template/run-actions.js", "$site/public/run-actions.js", "$site/public/framework-view.js"
    Copy-Item "$root/run-actions" $site -Recurse
    $links = foreach ($transport in $example.transports) {
        '<a href="~/run-actions/{0}/{1}.ps1" data-transport="{1}">Run</a>' -f $id, $transport
    }
    $markup = '<div class="docfx-run-actions" data-example-id="{0}">{1}</div>' -f $id, ($links -join '')
    $markup | Set-Content "$root/example.md"
    $views = [ordered]@{}
    $indexes = foreach ($tfm in 'net11.0', 'net10.0', 'netstandard2.0') {
        $directory = $tfm -replace '^net(\d+)\.0$', 'net$1'
        $prefix = if ($views.Count) { "_frameworks/$directory/" } else { '' }
        $views[$tfm] = @{ tfm = $tfm; directory = $directory; xref = "/${prefix}xrefmap.yml"; projects = @('Example') }
        New-Item -ItemType Directory -Path "$site/${prefix}api" -Force | Out-Null
        $markup.Replace('~/', '../') | Set-Content "$site/${prefix}api/example.html"
        'references: []' | Set-Content "$site/${prefix}xrefmap.yml"
        "${prefix}index.json"
    }
    @{
        schemaVersion = 1; apiPath = '/api/'; defaultView = 'net11.0'; viewOrder = @($views.Keys); views = $views
        availability = @{ sets = @('all'); pages = @{ 'example.html' = 0 } }
    } | ConvertTo-Json -Depth 6 | Set-Content "$site/framework-views.json"

    Test-SearchContract
    $build.globalMetadata._enableSearch = $false
    Test-SearchContract
    Clear-Content "$site/_frameworks/net10/xrefmap.yml"
    Test-SearchContract -Missing '_frameworks/net10/xrefmap.yml'
    'references: []' | Set-Content "$site/_frameworks/net10/xrefmap.yml"
    $build.postProcessors = @('ExtractSearchIndex')
    Test-SearchContract -Missing $indexes
    $build.postProcessors = @()
    $build.globalMetadata._enableSearch = $true
    Test-SearchContract -Missing $indexes
    foreach ($index in $indexes) { '{}' | Set-Content "$site/$index" }
    Test-SearchContract
    Clear-Content "$site/index.json"
    Test-SearchContract -Missing 'index.json'
} finally {
    Remove-Item -LiteralPath $root -Recurse -Force
}

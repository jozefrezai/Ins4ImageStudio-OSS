param(
    [string]$BaseUrl = "https://localhost:5001",
    [string]$UserName = $env:INS4_SMOKE_USERNAME,
    [string]$Password = $env:INS4_SMOKE_PASSWORD
)
$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($UserName) -or [string]::IsNullOrWhiteSpace($Password)) {
    throw "Set INS4_SMOKE_USERNAME and INS4_SMOKE_PASSWORD to a non-admin test account before running this check."
}

$session = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
$login = Invoke-WebRequest "$BaseUrl/Account/Login" -WebSession $session -UseBasicParsing
$tokenMatch = [regex]::Match($login.Content, 'name="__RequestVerificationToken"[^>]*value="([^"]+)"')
if (-not $tokenMatch.Success) { throw "The login page did not include its antiforgery token." }

$form = @{
    "Input.Login" = $UserName
    "Input.Password" = $Password
    "Input.RememberMe" = "false"
    "__RequestVerificationToken" = [System.Net.WebUtility]::HtmlDecode($tokenMatch.Groups[1].Value)
}
Invoke-WebRequest "$BaseUrl/Account/Login" -Method Post -Body $form -WebSession $session -UseBasicParsing | Out-Null

$settings = Invoke-WebRequest "$BaseUrl/Settings" -WebSession $session -UseBasicParsing
if ($settings.StatusCode -ne 200 -or $settings.Content -notmatch "Meta / Instagram" -or $settings.Content -notmatch "Buffer") {
    throw "Per-user Meta and Buffer connection settings were not rendered for the signed-in test account."
}
if ($settings.Content -match "ProtectedBufferApiKey|InstagramAccessToken|Buffer API Key") {
    throw "A legacy global publishing credential appeared in the user settings page."
}

Write-Host "Social settings page smoke check passed. It did not call Meta/Buffer or publish content."

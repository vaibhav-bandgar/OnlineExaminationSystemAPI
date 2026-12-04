# OnlineExaminationSystem API Test Script
# Usage:
#   .\test-api.ps1
#   .\test-api.ps1 -BaseUrl "http://localhost:5242" -Email "admin@example.com" -Password "YourPassword"

param(
    [string]$BaseUrl = "http://localhost:5242",
    [string]$Email = "",
    [string]$Password = "",
    [string]$CollegeAdminEmail = "",
    [string]$CollegeAdminPassword = "",
    [string]$TeacherEmail = "",
    [string]$TeacherPassword = "",
    [string]$StudentEmail = "",
    [string]$StudentPassword = ""
)

$ErrorActionPreference = "Stop"
$passed = 0
$failed = 0
$skipped = 0

function Test-Case {
    param(
        [string]$Name,
        [scriptblock]$Block
    )
    try {
        $result = & $Block
        if ($result -eq "SKIP") {
            Write-Host "[SKIP] $Name" -ForegroundColor Yellow
            $script:skipped++
        } else {
            Write-Host "[PASS] $Name" -ForegroundColor Green
            $script:passed++
        }
    } catch {
        Write-Host "[FAIL] $Name -> $($_.Exception.Message)" -ForegroundColor Red
        $script:failed++
    }
}

function Invoke-Api {
    param(
        [string]$Method,
        [string]$Path,
        [object]$Body = $null,
        [hashtable]$Headers = @{}
    )
    $uri = "$BaseUrl$Path"
    $params = @{
        Method      = $Method
        Uri         = $uri
        Headers     = $Headers
        ContentType = "application/json"
    }
    if ($null -ne $Body) {
        $params.Body = ($Body | ConvertTo-Json -Depth 5)
    }
    return Invoke-WebRequest @params -UseBasicParsing
}

Write-Host "=== Running API Tests against $BaseUrl ===" -ForegroundColor Cyan

# TC-01: API Reachability
Test-Case "TC-01: API is reachable (GET /WeatherForecast)" {
    $res = Invoke-Api -Method "GET" -Path "/WeatherForecast"
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
}

# TC-02: Super Admin Dashboard requires authentication
Test-Case "TC-02: Unauthenticated Super Admin Dashboard returns 401" {
    try {
        $null = Invoke-Api -Method "GET" -Path "/api/user/GetSuperAdminDashboard"
        throw "Expected 401 Unauthorized, but request succeeded"
    } catch [System.Net.WebException] {
        $status = [int]$_.Exception.Response.StatusCode
        if ($status -ne 401) { throw "Expected 401, got $status" }
    }
}

# TC-03: Invalid Login returns failure
Test-Case "TC-03: Invalid login credentials rejected" {
    try {
        $res = Invoke-Api -Method "POST" -Path "/api/auth/login" -Body @{
            email      = "invalid_user@example.com"
            password   = "WrongPassword123!"
            deviceId   = "test-device-1"
            deviceName = "PowerShell-Test"
        }
        $json = $res.Content | ConvertFrom-Json
        if ($json.success -eq $true) { throw "Expected login to fail, but succeeded" }
    } catch [System.Net.WebException] {
        $status = [int]$_.Exception.Response.StatusCode
        if ($status -notin @(400, 401)) { throw "Unexpected status $status" }
    }
}

# TC-04: Forgot Password with unknown email
Test-Case "TC-04: Forgot password with unknown email handled safely" {
    $res = Invoke-Api -Method "POST" -Path "/api/auth/forgot-password" -Body @{
        email = "nonexistent_user_12345@example.com"
    }
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
}

# Authenticated tests (run when -Email and -Password are provided)
$accessToken = $null
$refreshToken = $null

Test-Case "TC-05: Valid Login returns JWT accessToken and refreshToken" {
    if ([string]::IsNullOrWhiteSpace($Email) -or [string]::IsNullOrWhiteSpace($Password)) {
        return "SKIP"
    }
    $res = Invoke-Api -Method "POST" -Path "/api/auth/login" -Body @{
        email      = $Email
        password   = $Password
        deviceId   = "test-device-1"
        deviceName = "PowerShell-Test-1"
    }
    $json = $res.Content | ConvertFrom-Json
    $attempts = 0
    while (-not $json.success -and $json.errorMessage -eq "DEVICE_LIMIT_REACHED" -and -not [string]::IsNullOrWhiteSpace($json.data) -and $attempts -lt 5) {
        $attempts++
        $devices = $json.data | ConvertFrom-Json
        if ($devices.Count -gt 0) {
            $oldDeviceId = $devices[0].DeviceId
            $null = Invoke-Api -Method "POST" -Path "/api/auth/LogOutActiveAccout" -Body @{
                email      = $Email
                password   = $Password
                deviceId   = $oldDeviceId
                deviceName = "PowerShell-Cleanup"
            }
            $res = Invoke-Api -Method "POST" -Path "/api/auth/login" -Body @{
                email      = $Email
                password   = $Password
                deviceId   = "test-device-1"
                deviceName = "PowerShell-Test-1"
            }
            $json = $res.Content | ConvertFrom-Json
        } else {
            break
        }
    }
    if (-not $json.success -or [string]::IsNullOrWhiteSpace($json.accessToken)) {
        throw "Login failed or missing accessToken: $($res.Content)"
    }
    $script:accessToken = $json.accessToken
    $script:refreshToken = $json.refreshToken
}

Test-Case "TC-06: Super Admin Dashboard with valid JWT" {
    if ($null -eq $accessToken) { return "SKIP" }
    $res = Invoke-Api -Method "GET" -Path "/api/user/GetSuperAdminDashboard" -Headers @{
        Authorization = "Bearer $accessToken"
    }
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
}

Test-Case "TC-07: Super Admin Colleges & Users stats with valid JWT" {
    if ($null -eq $accessToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $accessToken" }
    $r1 = Invoke-Api -Method "GET" -Path "/api/user/colleges-stats" -Headers $headers
    $r2 = Invoke-Api -Method "GET" -Path "/api/user/Userstats" -Headers $headers
    if ($r1.StatusCode -ne 200 -or $r2.StatusCode -ne 200) { throw "Stats endpoint failed" }
}

Test-Case "TC-08: Refresh Access Token" {
    if ($null -eq $refreshToken) { return "SKIP" }
    $res = Invoke-Api -Method "POST" -Path "/api/auth/refresh-access" -Body @{
        refreshToken = $refreshToken
        deviceId     = "test-device-1"
        deviceName   = "PowerShell-Test-1"
    }
    $json = $res.Content | ConvertFrom-Json
    if ($json.success -eq $false) { throw "Refresh failed: $($json.errorMessage)" }
    if (-not [string]::IsNullOrWhiteSpace($json.accessToken)) { $script:accessToken = $json.accessToken }
    if (-not [string]::IsNullOrWhiteSpace($json.refreshToken)) { $script:refreshToken = $json.refreshToken }
}

Test-Case "TC-18: Get College Name list (public registration dropdown)" {
    $res = Invoke-Api -Method "GET" -Path "/api/user/GetCollegename"
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
}

Test-Case "TC-19: Super Admin Settings GET returns 200 with platformName" {
    if ($null -eq $accessToken) { return "SKIP" }
    $res = Invoke-Api -Method "GET" -Path "/api/superadmin/settings" -Headers @{ Authorization = "Bearer $accessToken" }
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
    $json = $res.Content | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace($json.platformName)) { throw "Missing platformName in settings response" }
}

Test-Case "TC-20: Super Admin Security Policy GET returns 200" {
    if ($null -eq $accessToken) { return "SKIP" }
    $res = Invoke-Api -Method "GET" -Path "/api/superadmin/security/policy" -Headers @{ Authorization = "Bearer $accessToken" }
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
    $json = $res.Content | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace($json.minPasswordLength)) { throw "Missing minPasswordLength in policy response" }
}

Test-Case "TC-21: Super Admin Security Sessions GET returns 200" {
    if ($null -eq $accessToken) { return "SKIP" }
    $res = Invoke-Api -Method "GET" -Path "/api/superadmin/security/sessions" -Headers @{ Authorization = "Bearer $accessToken" }
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
}

Test-Case "TC-22: Super Admin Audit Logs stats and data return 200" {
    if ($null -eq $accessToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $accessToken" }
    $r1 = Invoke-Api -Method "GET" -Path "/api/user/audit-logsstats" -Headers $headers
    $r2 = Invoke-Api -Method "GET" -Path "/api/user/audit-logsData" -Headers $headers
    if ($r1.StatusCode -ne 200 -or $r2.StatusCode -ne 200) { throw "Audit logs endpoint failed" }
}

Test-Case "TC-23: Super Admin Notifications stats and feed return 200" {
    if ($null -eq $accessToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $accessToken" }
    $r1 = Invoke-Api -Method "GET" -Path "/api/user/notifications-stats" -Headers $headers
    $r2 = Invoke-Api -Method "GET" -Path "/api/user/notifications" -Headers $headers
    if ($r1.StatusCode -ne 200 -or $r2.StatusCode -ne 200) { throw "Notifications endpoint failed" }
}

Test-Case "TC-24: Super Admin Reports KPIs, overview, health, and list return 200" {
    if ($null -eq $accessToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $accessToken" }
    $r1 = Invoke-Api -Method "GET" -Path "/api/superadmin/reports/kpis" -Headers $headers
    $r2 = Invoke-Api -Method "GET" -Path "/api/superadmin/reports/overview" -Headers $headers
    $r3 = Invoke-Api -Method "GET" -Path "/api/superadmin/system/health" -Headers $headers
    $r4 = Invoke-Api -Method "GET" -Path "/api/superadmin/reports" -Headers $headers
    if ($r1.StatusCode -ne 200 -or $r2.StatusCode -ne 200 -or $r3.StatusCode -ne 200 -or $r4.StatusCode -ne 200) { throw "Reports endpoint failed" }
}

Test-Case "TC-25: Super Admin Notification Preferences GET returns non-empty list" {
    if ($null -eq $accessToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $accessToken" }
    $res = Invoke-Api -Method "GET" -Path "/api/user/notifications-preferences" -Headers $headers
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
    $prefs = $res.Content | ConvertFrom-Json
    if ($prefs.Count -lt 1) { throw "Expected seeded notification preferences" }
}

Test-Case "TC-26: Super Admin Reports Excel & PDF export return 200" {
    if ($null -eq $accessToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $accessToken" }
    $r1 = Invoke-Api -Method "GET" -Path "/api/superadmin/reports/export?type=Users&format=excel" -Headers $headers
    $r2 = Invoke-Api -Method "GET" -Path "/api/superadmin/reports/export?type=Users&format=pdf" -Headers $headers
    if ($r1.StatusCode -ne 200 -or $r2.StatusCode -ne 200) { throw "Reports export failed" }
}

Test-Case "TC-27: Super Admin Reports details (Financial, Academic, Integrity) return 200" {
    if ($null -eq $accessToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $accessToken" }
    $res = Invoke-Api -Method "GET" -Path "/api/superadmin/reports/details" -Headers $headers
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
}

Test-Case "TC-09: Logout clears session" {
    if ($null -eq $accessToken) { return "SKIP" }
    $res = Invoke-Api -Method "POST" -Path "/api/auth/logout" -Body @{
        refreshToken = $refreshToken
        deviceId     = "test-device-1"
    } -Headers @{ Authorization = "Bearer $accessToken" }
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
}

# --- CollegeAdmin Tests ---
$caToken = $null
Test-Case "TC-28: CollegeAdmin login returns JWT" {
    if ([string]::IsNullOrWhiteSpace($CollegeAdminEmail) -or [string]::IsNullOrWhiteSpace($CollegeAdminPassword)) { return "SKIP" }
    $loginBody = @{
        email      = $CollegeAdminEmail
        password   = $CollegeAdminPassword
        deviceId   = "test-ca-device-1"
        deviceName = "PowerShell-Test"
    }
    $res = Invoke-Api -Method "POST" -Path "/api/auth/login" -Body $loginBody
    $json = $res.Content | ConvertFrom-Json
    if (-not $json.success -and $json.errorMessage -eq "DEVICE_LIMIT_REACHED") {
        $devices = $json.data | ConvertFrom-Json
        $firstId = $devices[0].refreshTokenId
        $null = Invoke-Api -Method "POST" -Path "/api/auth/LogOutActiveAccout" -Body @{
            email      = $CollegeAdminEmail
            password   = $CollegeAdminPassword
            deviceId   = $firstId
            deviceName = "PowerShell-Test"
        }
        $res = Invoke-Api -Method "POST" -Path "/api/auth/login" -Body $loginBody
        $json = $res.Content | ConvertFrom-Json
    }
    if (-not $json.success -or [string]::IsNullOrWhiteSpace($json.accessToken)) { throw "CollegeAdmin login failed: $($json.errorMessage)" }
    $script:caToken = $json.accessToken
}

Test-Case "TC-29: CollegeAdmin Dashboard returns 200 with KPIs" {
    if ($null -eq $caToken) { return "SKIP" }
    $res = Invoke-Api -Method "GET" -Path "/api/collegeadmin/dashboard" -Headers @{ Authorization = "Bearer $caToken" }
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
    $json = $res.Content | ConvertFrom-Json
    if ($null -eq $json.stats) { throw "Missing stats in dashboard response" }
}

Test-Case "TC-30: CollegeAdmin Teachers & Students GET return 200" {
    if ($null -eq $caToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $caToken" }
    $r1 = Invoke-Api -Method "GET" -Path "/api/collegeadmin/teachers?page=1&pageSize=20" -Headers $headers
    $r2 = Invoke-Api -Method "GET" -Path "/api/collegeadmin/students?page=1&pageSize=20" -Headers $headers
    if ($r1.StatusCode -ne 200 -or $r2.StatusCode -ne 200) { throw "Teachers or Students GET failed" }
}

Test-Case "TC-31: CollegeAdmin AuditLogs & Settings GET return 200" {
    if ($null -eq $caToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $caToken" }
    $r1 = Invoke-Api -Method "GET" -Path "/api/collegeadmin/audit-logs?page=1&pageSize=20" -Headers $headers
    $r2 = Invoke-Api -Method "GET" -Path "/api/collegeadmin/settings" -Headers $headers
    if ($r1.StatusCode -ne 200 -or $r2.StatusCode -ne 200) { throw "AuditLogs or Settings GET failed" }
}

Test-Case "TC-32: CollegeAdmin Exams, Results & Excel/PDF export return 200" {
    if ($null -eq $caToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $caToken" }
    $r1 = Invoke-Api -Method "GET" -Path "/api/collegeadmin/exams" -Headers $headers
    $r2 = Invoke-Api -Method "GET" -Path "/api/collegeadmin/results" -Headers $headers
    $r3 = Invoke-Api -Method "GET" -Path "/api/collegeadmin/results/export?format=excel" -Headers $headers
    $r4 = Invoke-Api -Method "GET" -Path "/api/collegeadmin/results/export?format=pdf" -Headers $headers
    if ($r1.StatusCode -ne 200 -or $r2.StatusCode -ne 200 -or $r3.StatusCode -ne 200 -or $r4.StatusCode -ne 200) { throw "CollegeAdmin Academics endpoint failed" }
}

# --- Teacher Tests ---
$trToken = $null
Test-Case "TC-37: Teacher login & Dashboard return 200" {
    if ([string]::IsNullOrWhiteSpace($TeacherEmail) -or [string]::IsNullOrWhiteSpace($TeacherPassword)) { return "SKIP" }
    $res = Invoke-Api -Method "POST" -Path "/api/auth/login" -Body @{
        email      = $TeacherEmail
        password   = $TeacherPassword
        deviceId   = "test-tr-device-1"
        deviceName = "PowerShell-Test"
    }
    $json = $res.Content | ConvertFrom-Json
    if (-not $json.success -or [string]::IsNullOrWhiteSpace($json.accessToken)) { throw "Teacher login failed: $($json.errorMessage)" }
    $script:trToken = $json.accessToken
    $dash = Invoke-Api -Method "GET" -Path "/api/teacher/dashboard" -Headers @{ Authorization = "Bearer $trToken" }
    if ($dash.StatusCode -ne 200) { throw "Teacher dashboard failed" }
}

Test-Case "TC-38: Teacher Question Bank & Exams GET return 200" {
    if ($null -eq $trToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $trToken" }
    $r1 = Invoke-Api -Method "GET" -Path "/api/teacher/questions" -Headers $headers
    $r2 = Invoke-Api -Method "GET" -Path "/api/teacher/exams" -Headers $headers
    if ($r1.StatusCode -ne 200 -or $r2.StatusCode -ne 200) { throw "Teacher questions or exams GET failed" }
}

Test-Case "TC-40: Teacher Exam Results Excel & PDF export return 200" {
    if ($null -eq $trToken) { return "SKIP" }
    $headers = @{ Authorization = "Bearer $trToken" }
    $examsRes = (Invoke-Api -Method "GET" -Path "/api/teacher/exams" -Headers $headers).Content | ConvertFrom-Json
    if ($examsRes.exams.Count -eq 0) { return "SKIP" }
    $eid = $examsRes.exams[0].examId
    $r1 = Invoke-Api -Method "GET" -Path "/api/teacher/exams/$eid/results" -Headers $headers
    $r2 = Invoke-Api -Method "GET" -Path "/api/teacher/exams/$eid/results/export?format=excel" -Headers $headers
    $r3 = Invoke-Api -Method "GET" -Path "/api/teacher/exams/$eid/results/export?format=pdf" -Headers $headers
    if ($r1.StatusCode -ne 200 -or $r2.StatusCode -ne 200 -or $r3.StatusCode -ne 200) { throw "Teacher results export failed" }
}

# --- Student Tests ---
$stToken = $null
Test-Case "TC-41: Student login, Dashboard, My Exams & Results return 200" {
    if ([string]::IsNullOrWhiteSpace($StudentEmail) -or [string]::IsNullOrWhiteSpace($StudentPassword)) { return "SKIP" }
    $res = Invoke-Api -Method "POST" -Path "/api/auth/login" -Body @{
        email      = $StudentEmail
        password   = $StudentPassword
        deviceId   = "test-st-device-1"
        deviceName = "PowerShell-Test"
    }
    $json = $res.Content | ConvertFrom-Json
    if (-not $json.success -or [string]::IsNullOrWhiteSpace($json.accessToken)) { throw "Student login failed: $($json.errorMessage)" }
    $script:stToken = $json.accessToken
    $headers = @{ Authorization = "Bearer $stToken" }
    $r1 = Invoke-Api -Method "GET" -Path "/api/student/dashboard" -Headers $headers
    $r2 = Invoke-Api -Method "GET" -Path "/api/student/exams" -Headers $headers
    $r3 = Invoke-Api -Method "GET" -Path "/api/student/results" -Headers $headers
    $r4 = Invoke-Api -Method "GET" -Path "/api/profile" -Headers $headers
    if ($r1.StatusCode -ne 200 -or $r2.StatusCode -ne 200 -or $r3.StatusCode -ne 200 -or $r4.StatusCode -ne 200) { throw "Student or profile endpoints failed" }
}

Test-Case "TC-48: Public Platform Branding GET returns 200" {
    $res = Invoke-Api -Method "GET" -Path "/api/platform/branding"
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
    $json = $res.Content | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace($json.platformName)) { throw "Missing platformName" }
}

Write-Host ""
Write-Host "=== Summary: $passed Passed, $failed Failed, $skipped Skipped ===" -ForegroundColor Cyan
if ($failed -gt 0) { exit 1 }

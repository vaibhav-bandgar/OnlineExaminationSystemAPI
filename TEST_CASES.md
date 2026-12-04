# OnlineExaminationSystem Test Cases

This document lists the test cases for the **OnlineExaminationSystem** (React + TypeScript frontend & ASP.NET Core backend).

## How to Run Automated API Tests
1. Start the ASP.NET Core API (`http://localhost:5242`).
2. Run the PowerShell test script:
   ```powershell
   # Run public/unauthenticated checks:
   .\test-api.ps1

   # Run full authenticated checks (JWT, Super Admin, Refresh, Logout):
   .\test-api.ps1 -Email "your-superadmin@example.com" -Password "YourPassword"
   ```

---

## 1. Authentication & JWT
| ID | Test Case | Endpoint / Page | Expected Result |
|----|-----------|-----------------|-----------------|
| TC-01 | API Reachability | `GET /WeatherForecast` | Returns `200 OK`. |
| TC-02 | Unauthenticated Super Admin Access | `GET /api/user/GetSuperAdminDashboard` | Returns `401 Unauthorized`. |
| TC-03 | Invalid Login Credentials | `POST /api/auth/login` | Returns `success: false` (or `401`). |
| TC-05 | Valid Login with JWT | `POST /api/auth/login` | Returns `success: true` with `accessToken` and `refreshToken`. |
| TC-08 | Refresh Access Token | `POST /api/auth/refresh-access` | Returns a new `accessToken` and `refreshToken`. |
| TC-09 | Logout | `POST /api/auth/logout` | Returns `200 OK` and invalidates the session. |

## 2. Concurrent Login / Device Limit
| ID | Test Case | Endpoint / Page | Expected Result |
|----|-----------|-----------------|-----------------|
| TC-10 | Login from Second Device (Within Limit) | `POST /api/auth/login` | Succeeds if active sessions < max allowed. |
| TC-11 | Login Exceeding Device Limit | `POST /api/auth/login` | Returns `code: "DEVICE_LIMIT_REACHED"` and prompts to log out active account. |
| TC-12 | Force Logout Active Account | `POST /api/auth/LogOutActiveAccout` | Logs out the previous device so the new login can proceed. |

## 3. Forgot Password & Reset
| ID | Test Case | Endpoint / Page | Expected Result |
|----|-----------|-----------------|-----------------|
| TC-04 | Forgot Password (Unknown Email) | `POST /api/auth/forgot-password` | Handled safely without crashing (`200 OK`). |
| TC-13 | Forgot Password (Valid Email) | `POST /api/auth/forgot-password` | Sends reset code email and returns `success: true`. |
| TC-14 | Verify Reset Code | `POST /api/auth/verify-reset-code` | Validates the OTP/code. |
| TC-15 | Reset Password | `POST /api/auth/reset-password` | Updates password; old password fails, new password succeeds. |

## 4. Super Admin Pages
| ID | Test Case | Endpoint / Page | Expected Result |
|----|-----------|-----------------|-----------------|
| TC-06 | Super Admin Dashboard | `GET /api/user/GetSuperAdminDashboard` | Returns dashboard stats with valid SuperAdmin JWT. |
| TC-07 | Colleges & Users Stats | `GET /api/user/colleges-stats`, `GET /api/user/Userstats` | Returns `200 OK` with stats data. |
| TC-16 | Audit Logs | `GET /api/user/audit-logsstats`, `GET /api/user/audit-logsData` | Returns `200 OK` with audit log entries. |
| TC-17 | Notifications | `GET /api/user/notifications-stats`, `GET /api/user/notifications` | Returns `200 OK` with notification data. |
| TC-18 | Get College Name List | `GET /api/user/GetCollegename` | Returns `200 OK` with active colleges for registration dropdown. |
| TC-19 | Platform Settings | `GET /api/superadmin/settings` | Returns `200 OK` with `platformName` and settings payload. |
| TC-20 | Security Policy | `GET /api/superadmin/security/policy` | Returns `200 OK` with password/2FA policy settings. |
| TC-21 | Active Sessions | `GET /api/superadmin/security/sessions` | Returns `200 OK` with active refresh-token sessions. |
| TC-22 | Audit Logs Verification | `GET /api/user/audit-logsstats`, `GET /api/user/audit-logsData` | Automated script check returns `200 OK` for both. |
| TC-23 | Notifications Verification | `GET /api/user/notifications-stats`, `GET /api/user/notifications` | Automated script check returns `200 OK` for both. |
| TC-24 | Reports Endpoints | `GET /api/superadmin/reports/kpis`, `overview`, `system/health`, `reports` | Returns `200 OK` for all 4 Reports endpoints. |
| TC-25 | Notification Preferences | `GET /api/user/notifications-preferences` | Returns `200 OK` with seeded notification preferences. |
| TC-26 | Reports Excel & PDF Export | `GET /api/superadmin/reports/export?type=Users&format=excel\|pdf` | Returns `200 OK` with Excel (`.xls`) or PDF (`.pdf`) report file. |
| TC-27 | Reports Tab Details | `GET /api/superadmin/reports/details` | Returns `200 OK` with live Financial, Academic, and Integrity tab data. |

## 5. College Admin Pages
| ID | Test Case | Endpoint / Page | Expected Result |
|----|-----------|-----------------|-----------------|
| TC-28 | CollegeAdmin Login | `POST /api/auth/login` | Returns `success: true` with `accessToken` and redirects to `/CollegeAdmin/Dashboard`. |
| TC-29 | CollegeAdmin Dashboard | `GET /api/collegeadmin/dashboard` | Returns `200 OK` with college-scoped KPIs, pending approvals, and recent activity. |
| TC-30 | Teachers & Students List | `GET /api/collegeadmin/teachers`, `GET /api/collegeadmin/students` | Returns `200 OK` with paginated teachers/students scoped to the college. |
| TC-31 | CollegeAdmin Audit Logs & Settings | `GET /api/collegeadmin/audit-logs`, `GET /api/collegeadmin/settings` | Returns `200 OK` with college-scoped audit logs and college profile/plan settings. |
| TC-32 | Create Teacher & Student | `POST /api/collegeadmin/teachers`, `POST /api/collegeadmin/students` | Creates active Teacher/Student in `Users` + `TeacherProfiles`/`StudentProfiles`. |
| TC-33 | Bulk Student CSV Upload | `POST /api/collegeadmin/students/bulk` | Imports valid CSV rows, skips duplicates, and returns `createdCount`/`skippedCount`. |
| TC-34 | RpPanel Slide-Over & Close Button | `/CollegeAdmin/Teachers`, `Students`, `AuditLogs` | Slide-over opens on right (`aside.rp-pn.on`, `aria-hidden="false"`) with styled `✕` close button; Escape/scrim/close button closes cleanly. |
| TC-35 | Mutual Exclusion of Drawers | `/CollegeAdmin/Teachers`, `/CollegeAdmin/Students` | Opening `+ Add Teacher`/`+ Add Student`/`Bulk CSV` closes any open detail panel, and clicking a table row closes the Add/Bulk panel so only one drawer is visible. |
| TC-36 | Add College Redirect | `/SuperAdmin/Colleges/New` | Submitting valid college data shows success toast and navigates to `/SuperAdmin/Colleges`. |

## 6. Teacher & Student Modules (Exam Core, Taking & Results)
| ID | Test Case | Endpoint / Page | Expected Result |
|----|-----------|-----------------|-----------------|
| TC-37 | Teacher Dashboard & Redirect | `/Teacher/Dashboard`, `GET /api/teacher/dashboard` | Teacher login redirects to `/Teacher/Dashboard` and loads KPIs + recent exams. |
| TC-38 | Question Bank CRUD | `GET/POST /api/teacher/questions`, `DELETE /api/teacher/questions/{id}` | Teacher can add, filter, view, and soft-delete questions scoped to college. |
| TC-39 | Exam Builder & Publish | `POST /api/teacher/exams`, `POST /api/teacher/exams/{id}/status` | Teacher creates exam from selected questions, auto-computes `TotalMarks`, and publishes it. |
| TC-40 | Teacher Exam Results | `GET /api/teacher/exams/{id}/results` | Teacher views student attempts, scores, and tab-switch counts. |
| TC-41 | Student Dashboard & My Exams | `/Student/Dashboard`, `GET /api/student/exams` | Student login redirects to `/Student/Dashboard` and lists published exams for their college. |
| TC-42 | Start Exam & Auto-Save | `POST /api/student/exams/{id}/start`, `POST /api/student/attempts/{aid}/answer` | Starts/resumes attempt, displays countdown timer, and auto-saves selected options. |
| TC-43 | Tab-Switch Detection | `POST /api/student/attempts/{aid}/tab-switch` | Increments `TabSwitchCount` on `visibilitychange` and auto-submits if limit is reached. |
| TC-44 | Submit & Result Review Mode | `POST /api/student/attempts/{aid}/submit`, `GET /api/student/results/{aid}` | Grades attempt, shows Pass/Fail score, and displays question-by-question review with explanations. |
| TC-45 | Bulk Question CSV Upload | `POST /api/teacher/questions/bulk`, `/Teacher/Questions` | Parses CSV with quoted fields, imports valid questions, skips invalid rows, and returns `createdCount`/`skippedCount`. |
| TC-46 | CollegeAdmin Exams Monitoring | `GET /api/collegeadmin/exams`, `POST /api/collegeadmin/exams/{id}/status`, `/CollegeAdmin/Exams` | Lists college-scoped exams with stats, status filters, and Publish/Close controls. |
| TC-47 | CollegeAdmin & Teacher Results Export | `GET /api/collegeadmin/results`, `/api/collegeadmin/results/export`, `/api/teacher/exams/{id}/results/export` | Displays student scores, tab-switch flags, and downloads Excel (`.xls`), PDF (`.pdf`), or CSV (`.csv`). |
| TC-48 | Global Platform Branding | `GET /api/platform/branding`, `/SuperAdmin/Settings` | Updating `platformName` and uploading a logo in SuperAdmin Settings persists to `PlatformSettings` and updates Sidebars, Login, Register, Forgot Password, and document title across all pages. |
| TC-49 | User Profile & Student Performance | `GET/PUT /api/profile`, `POST /api/profile/change-password`, `/Student/Performance`, `/Student/Settings` | Every role (`SuperAdmin`, `CollegeAdmin`, `Teacher`, `Student`) can edit own profile and change password; Student has 5 tabs including Performance analytics. |

---

## Adding More Test Cases
To add a new test to `test-api.ps1`, copy a `Test-Case` block:
```powershell
Test-Case "TC-XX: Your test description" {
    $res = Invoke-Api -Method "GET" -Path "/api/your-endpoint" -Headers @{ Authorization = "Bearer $accessToken" }
    if ($res.StatusCode -ne 200) { throw "Expected 200, got $($res.StatusCode)" }
}
```

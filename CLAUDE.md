# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What This Repo Is

A boilerplate template collection for full-stack web apps. The working templates live under `boilerplate-template/` — the top-level `backend/` and `frontend/` directories are where the actual application is being built.

## Personal Assistant Application

A full personal-management app (budget, loans, vehicles, books, goals, credit cards) using:
- **Backend:** `backend/dotnet/personal-assistant-api/` — ASP.NET Core 10 Web API, namespace `PersonalAssistant.Api`, EF Core with SQL Server `(localdb)\MSSQLLocalDB`, database `BudgetApp`
- **Frontend:** `frontend/angular/personal-assistant-web/` — Angular 21.1 standalone components, lazy-loaded routes, Bootstrap 5.3.8

### Domain model

All user-owned entities carry a `UserId` string (FK to ASP.NET Identity `AspNetUsers.Id`) and all controller queries filter by `User.FindFirstValue(ClaimTypes.NameIdentifier)`.

| Entity | Key fields |
|--------|-----------|
| `Category` | Name, Type (Income/Expense), Color, Icon, UserId |
| `Transaction` | Date, Amount, Description, Type (Income/Expense/Investment), CategoryId, Notes, IsExecuted, UserId |
| `Budget` | CategoryId, Month, Year, TargetAmount, UserId |
| `Goal` | Name, Description, TargetAmount, CurrentAmount, Deadline, Status (Active/Completed/Paused), UserId |
| `RecurringTransaction` | Description, Amount, Type, CategoryId, DayOfMonth, Notes, IsActive, UserId |
| `Account` | Name, Amount, AccountType (Regular/Investment), LastModified (DateOnly, auto-set to today on save), UserId |
| `AccountHistory` | AccountId (FK), Date (DateOnly), Amount — one row per account per day, upserted on every Account create/update |
| `AppSettings` | CutoffDay (1–31), PastColor, TodayColor, FutureColor — singleton row, UserId |
| `Loan` | Name, LoanAmount, StartDate (DateOnly), InterestRate, MonthlyPayment, TermMonths, InsuranceAmount, CurrentBalance, GoalAmount (decimal?), GoalDate (DateOnly?), UserId |
| `Book` | Title, Author, TotalPages, CurrentPage, StartDate (DateOnly), Status ("Reading"/"Paused"/"Wishlist"/"Completed"), TargetDate (DateOnly?), Notes, BookType ("Technology"/"Literature"), UserId |
| `BookProgress` | BookId (FK, cascade delete), Date (DateOnly), CurrentPage — one row per book per day, upserted via POST `/api/books/{id}/progress` |
| `BookTask` | BookId (FK), Title, IsDone — lab tasks for Technology books only |
| `Vehicle` | Name, Make, Model, Year, CurrentMileage, LicensePlate, Color, Notes, UserId |
| `LoanPayment` | LoanId (FK), Date (DateOnly), PrincipalAmount, InterestAmount, InsuranceAmount, AdditionalPrincipal, UserId |
| `VehicleFuel` | VehicleId (FK), Date (DateOnly), PricePerGallon, TotalAmount, Gallons |
| `VehicleMaintenance` | VehicleId (FK), Date (DateOnly), Mileage, Type, Price, Notes, NextDate? (DateOnly), NextMileage? — powers auto-reminders |
| `VehicleMileageHistory` | VehicleId (FK), Date (DateOnly), Mileage — one row per vehicle per day, auto-upserted |
| `VehicleReminder` | VehicleId (FK), Type, Title, IsDone — auto-(re)created from NextDate/NextMileage |
| `VehicleTodo` | VehicleId (FK), Title, IsDone |
| `CycleDayLog` | Date (DateOnly), Flow, BreastTenderness (0–3), BasalTemp?, CervicalMucus, LhTest, Intercourse, Notes, UserId — one row per user per day (unique UserId+Date), upserted via PUT `/api/fertility/logs/{date}` |
| `WorkoutSession` | Date (DateOnly), Type, MuscleGroups (comma separated), DurationMinutes, Effort (RPE 1–10), Notes, UserId — load = duration × effort |
| `WorkoutSet` | WorkoutSessionId (FK, cascade), Exercise, ExerciseOrder, SetOrder, Reps?, Seconds? (timed work, e.g. farmer walk), Weight?, Unit (lb/kg) — sent and returned grouped as `exercises` on the session; volume = reps × weight (informative, the score load stays duration × effort) |
| `DailyCheckIn` | Date (DateOnly), SleepHours, SleepQuality/Soreness/Fatigue/Stress (1–5), RestingHeartRate?, SickOrInjured, UserId — one row per user per day, upserted via PUT `/api/workouts/checkins/{date}` |
| `KnowledgeNode` | Name, Description, Color, Icon, Notes, ParentId? ("part of" grouping, self FK), X?/Y? (saved graph position), UserId |
| `KnowledgeLink` | FromNodeId, ToNodeId, Type ("Prerequisite"/"Related"), UserId — unique (From, To, Type); NoAction FKs, the controller cleans up on node delete |
| `KnowledgeItem` | NodeId (FK cascade), Title, Kind ("Read"/"Practice"/"Question"), Url?, Points, Order, IsDone, CompletedAt?, Notes — no UserId, owned through its node |
| `CreditCard` | Name, LastFourDigits, Color, Notes, CreatedAt, UserId |
| `CreditCardCategory` | Name, Color, Icon, UserId |
| `CreditCardCategoryLimit` | CreditCardCategoryId (FK), Month, Year, Amount, UserId |
| `CreditCardStatement` | CreditCardId (FK), FileName, BlobName, Status (Pending/…), ErrorMessage, UploadedAt, ProcessedAt?, StatementMonth?, StatementYear?, TotalAmount? |
| `CreditCardTransaction` | StatementId (FK), CreditCardId (FK), Date (DateOnly), Description, Amount, Type (Expense/…), CreditCardCategoryId?, Notes, IsAiClassified, CreatedAt, UserId |
| `SecurityEvent` | UserId, UserName?, Email? (snapshot at event time), Type (see `SecurityEventType`), OccurredAt (UTC), IpAddress?, UserAgent? |
| `PushSubscription` | Endpoint, P256dh, Auth, CreatedAt, UserId — Web Push VAPID subscription |
| `NotificationLog` | Type ("expired-transaction"/"maintenance-due"), EntityId (string), SentDate (DateOnly), UserId — dedupes push sends |
| `Technology` | Name, Color, Icon, Notes, CategoryId (FK to TechnologyCategory, nullable), UserId |
| `TechnologyPracticeSection` | TechnologyId (FK, cascade), Title — named subsection grouping practice items (e.g. "1. Fundamentos") |
| `TechnologyPracticeItem` | SectionId (FK, cascade to TechnologyPracticeSection — no direct Technology FK), Title, Subcategory, Points, Order, IsDone, CompletedAt (DateOnly?), Notes — one-time checklist entry; date+notes are set/cleared server-side when IsDone toggles; Order preserves creation/import sequence |
| `TechnologyTheorySection` | TechnologyId (FK, cascade), Title — same grouping concept as TechnologyPracticeSection, for theory questions |
| `TechnologyTheoryQuestion` | SectionId (FK, cascade to TechnologyTheorySection), Question, Subcategory, Points, Order, IsMastered, AnsweredAt (DateOnly?), Notes — same toggle pattern as TechnologyPracticeItem |
| `TechnologyCategory` | Name, Color, Icon, UserId — groups technologies themselves; unrelated to (and not to be confused with) `TechnologyPracticeSection`/`TechnologyTheorySection`, which group topics *within* a technology |
| `TechnologyCompletionHistory` | TechnologyId, ItemType (`TopicType` enum: Practice/Theory), ItemId, SectionTitle, ItemTitle, Points, CompletedDate — append-only row written whenever a practice item or theory question is toggled to done/mastered |
| `StudyAudioSession` | TechnologyId, TheorySectionId, SessionNumber (1-based position of the theory section, i.e. track number), Title, Album, Status ("Draft"/"Ready"), BlobName, DurationSeconds?, Ssml, GeneratedAt, UserId — one row per (technology, theory section); user authors/saves SSML first, then a separate call synthesizes and stores the MP3 |

### Connection string

```
Server=(localdb)\MSSQLLocalDB;Database=BudgetApp;Trusted_Connection=True;TrustServerCertificate=True;
```

### Backend commands (run from `backend/dotnet/personal-assistant-api/`)

```bash
dotnet build PersonalAssistant.Api.csproj   # bare `dotnet build` is ambiguous — folder also holds PersonalAssistantApi.slnx
dotnet run                          # API at https://localhost:7146 / http://localhost:5082
dotnet ef migrations add <Name>     # requires: dotnet tool install -g dotnet-ef
dotnet ef database update
```

`personal-assistant-api.http` in the project root contains ready-made REST client requests for manual testing.

### Frontend commands (run from `frontend/angular/personal-assistant-web/`)

```bash
npm install
ng serve        # dev server at http://localhost:4200
ng build        # defaults to the production configuration
ng test
ng test --include=src/app/path/to/file.spec.ts   # single file
```

### Docker (local full stack)

```bash
docker compose up --build     # sql (mssql:2022) + api (:5085) + frontend (:4200, nginx)
```

Requires `SA_PASSWORD` and `JWT_KEY` env vars (or a `.env` file). The `api` service waits on the SQL healthcheck. The frontend image builds with `ng build --configuration docker` and serves through nginx, which reverse-proxies `/api/` to `API_UPSTREAM` (`default.conf.template`, templated by the nginx image at container start).

**Angular build configurations ↔ environment files** (`fileReplacements` in `angular.json`, all replacing `src/environments/environment.ts`):

| Configuration | Environment file | `apiBase` |
|---|---|---|
| `development` (default for `ng serve`) | `environment.ts` | `http://localhost:5085` |
| `production` (default for `ng build`) | `environment.production.ts` | legacy Azure App Service URL (decommissioned — superseded by the `azure` configuration below) |
| `docker` | `environment.docker.ts` | `http://localhost:5085` |
| `azure` | `environment.azure.ts` | `''` (relative — same-origin nginx proxies `/api/` to the container app) |

`API_BASE` in `constants/index.ts` reads `environment.apiBase`; `getApiBase()` layers a `localStorage['__PERSONAL_ASSISTANT_API_URL__']` override on top for the PWA/mobile dynamic-URL flow (see `api-url.interceptor.ts`).

### Deployment

Two paths to ship to production (Azure Container Apps):

- **Manual:** `deploy-azure-containers.ps1` — builds+pushes both Docker images locally and updates the two live Container Apps in place (add `-CreateInfra` only for a first-time provision). Requires Docker Desktop running and a `-DockerHubToken`.
- **GitHub Actions:** `.github/workflows/personal-assistant-ci.yaml`. The `backend`/`frontend` jobs (build+test) run automatically on every push/PR to `main`. The `docker` job (build+push both images to Docker Hub, tagged `latest` + a UTC `yyyyMMddHHmmss` timestamp) and the `deploy` job (`az containerapp update` on both apps to that tag) only run when a GitHub **Release is published** — pushing to `main` alone never builds images or touches production. Requires repo secrets `DOCKERHUB_USERNAME`, `DOCKERHUB_TOKEN`, `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` (OIDC federated login via `azure/login@v2`, app registration `contributor` scoped to the resource group with a federated credential for this repo/branch).

**Live Azure resource names don't match the `personal-assistant-*` rebrand** — deliberately left as-is to avoid downtime risk on the actively-used production instance: resource group `budget-app`, Container Apps environment `budget-env`, Container Apps `budget-api`/`budget-frontend`. Docker Hub repos (`ccassob/personal-assistant-api`, `ccassob/personal-assistant-web`) and the local database name (`BudgetApp`, see [Connection string](#connection-string)) each follow their own separate, also-mismatched naming — don't assume any of these three naming schemes align with each other or with the codebase's `PersonalAssistant.*` namespaces.

**`k8s/` — local-only Kubernetes path, unrelated to the Azure deploy above.** `k8s/deploy.ps1` builds both images locally, loads them into `minikube`, and applies the manifests (`kustomization.yaml` + `namespace`/`sql`/`api`/`frontend`/`ingress`) to run the full stack under minikube for local testing — it does not touch Azure and is not part of the production deployment path.

## Architecture

### Backend (`backend/dotnet/personal-assistant-api/`)

- `Models/` — EF Core entity classes (one file per entity), plus request/response DTOs for migrated controllers (currently just `CategoryDto`, `CreateCategoryRequest`, `UpdateCategoryRequest`)
- `Data/PersonalAssistantDbContext.cs` — DbContext; all decimal fields use precision (18,2)
- `Controllers/` — one controller per entity (21 total) plus `DashboardController`, `AuthController`, and `HealthController`; all entity controllers have `[Authorize]`
- `Services/` — utility services registered without interfaces (`PushNotificationService`, `TextToSpeechService`, `Mp3TaggingService`, `StudyAudioService`, `DocumentIntelligenceService`, `AnthropicClassificationService`, `AssistantContextBuilder`, `AssistantService`), plus the start of a per-entity service layer (`ICategoryService`/`CategoryService`, `Result`/`Result<T>`, `ResultExtensions`) — see "Service layer migration" below. Two exceptions get an interface solely so `CreditCardsController` can be tested against a fake instead of hitting real Azure Storage/Document Intelligence/Claude (see `CreditCardsControllerTests`): `BlobStorageService`/`IBlobStorageService` (other consumers, e.g. `StudyAudioService`, still inject the concrete class) and `StatementExtractionPipeline`/`IStatementExtractionPipeline` (the orchestrator that chains `DocumentIntelligenceService` → `AnthropicClassificationService` — those two underlying services stay interface-free, only the orchestrator has one). A third exception: `IAssistantChatModel`/`AzureOpenAiChatModel` (singleton) wraps the Foundry chat call so `AssistantControllerTests` can fake the model; `AssistantContextBuilder`/`AssistantService` stay concrete
- `Options/` — strongly-typed config sections bound via `Configure<T>(builder.Configuration.GetSection(...))`: `AzureSpeechOptions` ("AzureSpeech": Region/ApiKey/OutputFormat, used by `TextToSpeechService` for Azure Speech REST TTS), `DocumentIntelligenceOptions`, `AnthropicOptions`, `NotificationOptions`, `AssistantOptions` ("Assistant": Endpoint = OpenAI-compatible `https://<resource>.openai.azure.com/openai/v1/`, Deployment, optional ApiKey — empty means Entra ID/managed identity — plus MaxMessages/MaxMessageChars/MaxOutputTokens/RequestsPerMinute)
- `Program.cs` — registers DbContext, ASP.NET Core Identity (`AddIdentity<IdentityUser, IdentityRole>`), JWT Bearer auth, CORS (only origins in `Cors:AllowedOrigins`, comma-separated; docker env `CORS_ALLOWED_ORIGINS`; same-origin Azure needs none), OpenAPI (dev only)
- `Migrations/` — EF Core migration history

**Controller routing:** Multi-word controllers use a hardcoded kebab-case `[Route]` attribute (e.g., `[Route("api/recurring-transactions")]`), not `[controller]`.

**API endpoints:**

| Controller | Route | Notable extras |
|---|---|---|
| AuthController | `api/auth` | POST `/register` (email, password, displayName → JWT; 403 unless `Auth:PasswordRegistrationEnabled`, closed by default); POST `/login` (email, password → JWT; 5 failures lock the account for 15 min); GET `/me` (requires auth); GET `/security-events?page=&pageSize=` (requires auth; paginated `{ items, total, page, pageSize, totalPages }`, default 20 per page, max 100; sign-ins, failures, lockouts and password changes, written by `SecurityEventService`, which also pushes alerts for lockout, password change and sign-in from a new browser); GET/POST `/password` (requires auth; status `hasPassword`, and change — or first-time set for Google-only accounts); GET `/google/config` (public client id, empty = disabled, plus `registrationEnabled`); POST `/google` (Google ID token → same app JWT; matches by linked Google login, else by Gmail/Workspace email; new accounts only for `GoogleAuth:AllowedEmails`) — config section `GoogleAuth` (`ClientId`, `AllowedEmails`), docker env `GOOGLE_CLIENT_ID`/`GOOGLE_ALLOWED_EMAILS` |
| CategoriesController | `api/categories` | |
| TransactionsController | `api/transactions` | GET: `?categoryId`, `?type`, `?month`, `?year` — when month+year provided, filters by billing period; DELETE (no id) bulk-deletes with same filters; POST `/import` bulk-creates from CSV rows |
| BudgetsController | `api/budgets` | GET: `?month`, `?year`; GET `/year-summary?year=` and POST `/upsert` power the Limits matrix tab |
| GoalsController | `api/goals` | |
| RecurringTransactionsController | `api/recurring-transactions` | Sorted by DayOfMonth; POST `/generate?month=&year=` creates transactions from active templates, splitting by CutoffDay |
| AccountsController | `api/accounts` | GET `/{id}/history` returns last 6 months of AccountHistory ordered by date |
| LoansController | `api/loans` | Ordered by Name; GET/POST `/{id}/payments`, PUT/DELETE `/{id}/payments/{paymentId}` — payment ledger, `effectiveBalance` computed as LoanAmount − payments |
| BooksController | `api/books` | Ordered Reading→Paused→Wishlist→Completed then by Title (in-memory sort); GET `/{id}/progress` returns full BookProgress history; POST `/{id}/progress` upserts today's entry and updates Book.CurrentPage; GET/POST `/{id}/tasks`, PUT/DELETE `/{id}/tasks/{taskId}` — lab task CRUD |
| VehiclesController | `api/vehicles` | Ordered by Name; nested sub-resources per vehicle: `/maintenance`, `/fuel`, `/mileage-history` (GET only), `/todos`, `/reminders` — maintenance/fuel writes auto-upsert VehicleMileageHistory and regenerate reminders from NextDate/NextMileage |
| TechnologiesController | `api/technologies` | Ordered by Name; GET/GetById merge computed scoring fields (`practiceEarnedPoints`/`practiceTotalPoints`/`theoryEarnedPoints`/`theoryTotalPoints`/`totalScore`/`level`) into the response — `totalScore` is proportional (`round(100 * earned / possible)` over the combined practice+theory pool, not a fixed 70/30 split); nested sub-resources per technology: `/practice-sections`, `/theory-sections` (GET/POST/PUT/DELETE — DELETE cascades its items/questions explicitly in code) and `/practice-items`, `/theory-questions` (GET/POST/PUT/DELETE — POST requires a `sectionId` belonging to that technology and assigns the next `Order`; PUT toggles IsDone/IsMastered and sets/clears CompletedAt/AnsweredAt server-side, and appends a `TechnologyCompletionHistory` row); POST `/import-csv` bulk-imports topics from raw CSV text (`Category,Subcategory,Name,Type,Points`) — creates/reuses practice/theory sections by **Subcategory** name (col 2, e.g. "Fundamentos"), stores **Category** (col 1) as an informative field on the topic, skips rows duplicating an existing (Subcategory, Name) pair, collects per-row errors instead of failing the whole import, and returns `{ imported, skipped, errors }` |
| TechnologyCategoriesController | `api/technology-categories` | CRUD for `TechnologyCategory` groupings; `Technology.CategoryId` optionally references one |
| StudyAudioController | `api/technologies/{technologyId}/study-audio` | Nested under a technology; one `StudyAudioSession` per `TechnologyTheorySection` ("session"/track, numbered by section order). GET lists sessions with question counts and status; PUT `/{sectionId}/ssml` upserts user-authored SSML (Status "Draft"); POST `/{sectionId}/generate` synthesizes the MP3 from the saved SSML via `TextToSpeechService` (Azure Speech REST TTS) + `Mp3TaggingService`, uploads it via `BlobStorageService`, and sets Status "Ready"; GET `/{sectionId}/file` streams the MP3; DELETE removes the session row and its blob |
| CreditCardsController | `api/credit-cards` | CRUD; GET `/spending`; statement pipeline runs synchronously in-request via `IStatementExtractionPipeline` (Document Intelligence OCR → Claude Haiku classification): POST `/{cardId}/statements` uploads PDF to Blob Storage, runs the pipeline, and returns the finished statement (`Status="Processed"` with transactions, or `Status="Failed"` with `ErrorMessage` — always `200 OK`, a pipeline failure is a business result, not an HTTP error) in the same response; POST `/statements/{id}/reprocess` re-downloads the existing blob and reruns the pipeline, replacing transactions idempotently; GET/PUT/DELETE under `/statements/{id}` and `/transactions/{id}` for reviewing extracted rows; POST `/statements/{statementId}/transactions` creates a manual transaction on an existing statement, and PUT `/transactions/{id}` now updates all six fields (Date/Description/Amount/Type/CreditCardCategoryId/Notes, shared `UpsertTransactionRequest` DTO) — both validate (non-empty description, positive amount, `Type` in Expense/Credit, category ownership) and, together with DELETE, recompute the parent statement's `TotalAmount`/`StatementMonth`/`StatementYear` via `RecomputeStatementAggregatesAsync` (a statement can now be `Processed` with 0 transactions, in which case those three fields go to `0`/`null`/`null`) |
| FertilityController | `api/fertility` | GET/PUT/DELETE `/logs`; GET `/calendar?month=&year=` and `/summary` return per-day states (Period/Fertile/Caution/Safe) predicted by `CyclePredictionService` (calendar + symptoms, conservative: Safe only after confirmed ovulation +3 days or in regular cycles with ≥3 cycles of data) |
| WorkoutsController | `api/workouts` | `/sessions` CRUD; GET/PUT `/checkins/{date}` (GET returns 204 when missing); GET `/readiness?date=` → score 0–100 from `ReadinessScoreService` (wellness 50%, 7-vs-28-day load 30%, rest 20%; load ignored until 4 weeks of history; sick/injured forces 0; Green ≥70, Yellow ≥40, else Red); GET `/weekly-load?date=&weeks=8`. UI: `/workouts`, and a line in the dashboard Today card |
| KnowledgeMapController | `api/knowledge` | GET `/graph` (nodes with mastery/status/locked, links, recommended next); node CRUD + PUT `/nodes/{id}/position`; POST/DELETE `/links`; items under `/nodes/{id}/items` and `/items/{id}`; POST `/nodes/{id}/import-csv` (`Title,Kind,Points,Url`). Rules in `KnowledgeMapService`: mastery = done/total points over the node and its descendants, mastered at >= 80, locked while a direct prerequisite is not mastered, no prerequisite cycles. UI: `/knowledge-map` (Cytoscape.js) — the map shows only top nodes; selecting one shows it alone with its direct children, clicking the background goes up a level |
| CreditCardCategoriesController | `api/credit-card-categories` | |
| CreditCardCategoryLimitsController | `api/credit-card-category-limits` | GET `/year-summary`; POST `/upsert` — mirrors BudgetsController's Limits pattern |
| AppSettingsController | `api/app-settings` | Singleton; GET auto-creates with defaults; PUT upserts |
| AssistantController | `api/assistant` | POST `/chat` `{ messages:[{role,content}], today? }` → `{ reply }`; finance chatbot (Nivel 2, no tools): `AssistantContextBuilder` injects a compact text summary of the user's current billing period (income/expense/top categories, limits, accounts, loans, active goals, credit card spend) into the system prompt, sent to a model deployed in Azure AI Foundry (`gpt-5-mini` on `personal-assistant-foundry`, westus3). History lives in the browser (`sessionStorage`); rate limited per user (`assistant` policy). Never includes Fertility data. UI: `/assistant` |
| NotificationsController | `api/notifications` | Web Push (VAPID): GET `/public-key`, POST/DELETE `/subscribe`, POST `/dispatch` sends due notifications and logs to NotificationLog (dedup) |
| HealthController | `api/health` | Unauthenticated liveness check, used by container/App Service probes. `GET /api/health/ready` (mapped in `Program.cs`) also checks the database; the frontend splash (`WakeUpService`) calls it on load to wake a scaled-to-zero API and paused SQL |
| DashboardController | `api/dashboard/summary?month=&year=` | Returns totalIncome, totalExpense, netBalance, totalInvested, spendingByCategory, budgetVsActual, goals |
| DashboardController | `api/dashboard/today?date=yyyy-MM-dd` | Pending items for the dashboard "Today" card: unexecuted transactions and open vehicle reminders (≤30 days or ≤500 mileage) and active goals near deadline (≤30 days); 5 items per block plus total |
| DashboardController | `api/dashboard/trend?months=6` | Returns net balance per billing period for the last N months |

**Auth pattern in controllers:** Every entity controller declares `private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;` and all DB queries filter by `UserId == CurrentUserId`. On POST/PUT, the controller sets `entity.UserId = CurrentUserId` before saving.

**Service layer migration (in progress):** `CategoriesController` is the only controller migrated so far to a per-entity service layer (`ICategoryService`/`CategoryService`) — the controller is a one-line-per-action HTTP translator: it calls the service and maps the result via `Result`/`Result<T>` (`Services/Result.cs`) through the `ToActionResult`/`ToNoContentResult` extension methods (`Services/ResultExtensions.cs`). Request/response shapes go through DTOs (`CategoryDto`, `CreateCategoryRequest`, `UpdateCategoryRequest` in `Models/`) mapped with Mapster (`.Adapt<T>()`, no injected `IMapper`). This pattern does **not** apply to the other ~23 controllers yet — they still mix EF Core queries and business logic directly in the controller method, as described per-controller in the table above. Don't assume `Result`/DTO/service conventions outside `CategoriesController` without checking the specific controller first.

**JWT config** (in `appsettings.Development.json`): `Jwt:Key`, `Jwt:Issuer` (`"personal-assistant-api"`), `Jwt:Audience` (`"personal-assistant-frontend"`), `Jwt:ExpiresInMinutes` (1440). Token carries `NameIdentifier`, `Email`, and `Name` claims.

**Billing period logic (used in Transactions, Dashboard, RecurringTransaction generate):**
- Period starts on `CutoffDay` of the selected month and ends the day before `CutoffDay` of the next month.
- `GetPeriod(cutoffDay, month, year)` is a private static helper duplicated in both `TransactionsController` and `DashboardController`.

**Transaction ordering:** `OrderByDescending(IsExecuted).ThenBy(Date)` — executed rows sort first by date ascending, non-executed rows appear below.

**RecurringTransaction generate split rule:** If `DayOfMonth >= CutoffDay`, the transaction lands in the selected month; if `DayOfMonth < CutoffDay`, it lands in the next month.

### Frontend (`frontend/angular/personal-assistant-web/src/app/`)

All components are standalone; routes use `loadComponent` for lazy loading. No NgModules.

**Directory layout:**
- `views/` — one subfolder per feature: `dashboard`, `transactions`, `categories`, `budgets`, `goals`, `recurring-transactions`, `accounts`, `loans`, `books`, `vehicles`, `credit-cards`, `credit-card-categories`, `credit-card-category-limits`, `technologies`, `technology-dashboard`, `technology-categories`, `technology-audio`, `settings`, `change-password`, `security-activity`, `knowledge-map`, `assistant`, `workouts`, `auth`
- `layouts/` — `MainLayout` (root shell with `<router-outlet>`), `VerticalLayout` (sidebar + topbar + content + footer), `Sidenav`, `Topbar`, `Footer`
- `core/services/api/` — one service per entity plus `DashboardService`; all use `HttpClient` with `API_BASE` from `constants/index.ts` (resolved from the active environment file — see Docker section above)
- `core/services/auth.service.ts` — JWT stored in `localStorage` under `personal_assistant_token`; exposes `login()`, `register()`, `logout()`, `isLoggedIn`, `userEmail`, `userName`
- `core/interceptors/auth.interceptor.ts` — `HttpInterceptorFn` that injects `Authorization: Bearer <token>` on every request
- `core/interceptors/api-url.interceptor.ts` — rewrites `API_BASE` for PWA/mobile dynamic base URL
- `core/guards/auth.guard.ts` — redirects unauthenticated users to `/login`
- `core/services/layout.service.ts` — implements `CanActivate`; manages theme and sidenav state via Angular signals, persisted to `sessionStorage`
- `constants/index.ts` — `API_BASE` URL and `menuItems` array (sidebar nav links); add new pages here

**Routing:** `/login` is a standalone route (no `MainLayout`). All feature routes are children of `MainLayout`, guarded by both `LayoutService` and `authGuard`. The wildcard `**` redirects to `/login`.

**Sub-nav grouping:** `Transactions`, `RecurringTransactions`, `Categories`, and `Budgets` are four separate routes/components, but `Recurring`, `Categories`, and `Limits` are not in the sidebar (`constants/index.ts` menu only links `/transactions`, labeled "Budget") — each of the four views renders its own inline Bootstrap `nav-tabs` bar (`routerLink` + `routerLinkActive`) so they read as one section. `CreditCards`, `CreditCardCategories`, and `CreditCardCategoryLimits` follow the same pattern under the "Credit Cards" sidebar entry. `Technologies`, `TechnologyDashboard`, `TechnologyCategories`, and `TechnologyAudio` follow it too, under the "Tech Mastery" sidebar entry (only `/technologies` is in `menuItems`) — four tabs: Catálogo, Dashboard, Categorías, Audios.

**Adding a new page** requires three things: a component in `views/<feature>/`, a route entry in `app.routes.ts` (as a child of `MainLayout`), and a menu entry in `constants/index.ts`.

**View component conventions:**
- Self-contained: inline template, no separate HTML file.
- Modals rendered inline with `@if (showModal)` — no Bootstrap JS or ng-bootstrap modal service.
- Pattern: `showModal` boolean + `form` object reset by `openForm(item?)` / `closeForm()`.
- Template control flow: Angular 17+ block syntax (`@if`, `@for`, `@empty`) — not `*ngIf` / `*ngFor`.

**UI stack:** Bootstrap 5.3.8, Iconify icons (`iconify-icon` web component with `tabler:icon-name`; requires `CUSTOM_ELEMENTS_SCHEMA`), ApexCharts (`ng-apexcharts`; import `NgApexchartsModule` + individual Apex types), ng-bootstrap.

**Styles:** SCSS in `src/assets/scss/`; theme variables in `_variables.scss` and `_variables-dark.scss`; entry point `app.scss`.

**Path aliases** (configured in `tsconfig.json`): `@core/*`, `@layouts/*`, `@app/components/*`, `@/*`.

**Transaction date tags:** Past/Today badges shown on transaction rows when `IsExecuted` is false. Colors come from `AppSettings` (PastColor, TodayColor). No Future tag is shown.

### Integration tests (`backend/dotnet/personal-assistant-api.Tests/`)

Run with `dotnet test PersonalAssistantApi.slnx` from `backend/dotnet/personal-assistant-api/` (bare `dotnet test` is ambiguous there — the folder also holds `PersonalAssistant.Api.csproj`), or `dotnet test` from `backend/dotnet/personal-assistant-api.Tests/` directly.

- `PersonalAssistantApiFactory` extends `WebApplicationFactory<Program>`, swaps SQL Server for `InMemoryDatabase`, and replaces JWT Bearer with `TestAuthHandler` (scheme name `"Test"`) so all requests are automatically authenticated as user id `TestAuthHandler.UserId` (`"test-user-id"`).
- `ResetDatabase()` wipes and recreates the in-memory DB between tests. `Seed<T>()` / `SeedMany<T>()` insert rows directly.
- When seeding entities that have `UserId`, set it to `TestAuthHandler.UserId` so they pass controller-level ownership filters.
- Test classes use `IClassFixture<PersonalAssistantApiFactory>` and call `factory.ResetDatabase()` in the constructor.

## Template Variants (reference only)

| Path | Stack |
|------|-------|
| `boilerplate-template/Angular/Admin/` | Angular 21.1, full Inspinia admin dashboard |
| `boilerplate-template/Angular/StarterKit/` | Angular 21.1, minimal starter |
| `boilerplate-template/ASP.Net Core MVC/Inspinia/` | .NET 10 MVC, full Inspinia admin dashboard |
| `boilerplate-template/ASP.Net Core MVC/Starterkit/` | .NET 10 MVC, minimal starter |
| `boilerplate-template/ASP.Net Core10x/Inspinia/` | .NET 10 (non-MVC), full dashboard |
| `boilerplate-template/ASP.Net Core10x/Starterkit/` | .NET 10 (non-MVC), minimal starter |

HTML documentation for the Inspinia theme: `boilerplate-template/Angular/Docs/index.html` and `boilerplate-template/ASP.Net Core MVC/Docs/index.html`.

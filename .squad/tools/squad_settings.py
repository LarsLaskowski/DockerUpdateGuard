"""Per-repository settings for the squad tools (.NET profile). Seeded once by adopt-template and kept on
later refreshes; the scripts that import it are template-managed."""

# Base branch the gates diff against (merge base with HEAD); fetch it before running the gates.
BASE_REF = "origin/main"

# Tier `patch` (.squad/routing.md, *Tiers*; scope-check.py --tier patch): changed lines outside specs/ at most.
PATCH_MAX_LINES = 30

# Who approves a feature's spec before it is planned (.squad/orchestration.md, *Spec approval*): "lead" or "pm".
SPEC_APPROVAL = "lead"

# Size of the squad's working records (.squad/tools/plan-check.py): words of plan.md per tier (a `Plan size:` line
# under its header allows up to twice as many), and of spec.md SPEC_BASE_WORDS plus SPEC_WORDS_PER_CRITERION per
# acceptance criterion, at most SPEC_MAX_WORDS. A feature of at most SMALL_FEATURE_CRITERIA criteria and no security
# area may let its criteria be its scenarios. Each is a ceiling for the largest change of its kind, not a target.
PLAN_MAX_WORDS = {"tests": 800, "trivial": 800, "standard": 2500, "security": 4000}
SPEC_BASE_WORDS = 300
SPEC_WORDS_PER_CRITERION = 200
SPEC_MAX_WORDS = 2500
SMALL_FEATURE_CRITERIA = 3

# Rules of the template's baseline (.squad/dotnet-rules.editorconfig) or the SonarQube Cloud profile the code does not
# meet yet, each with the issue that brings it up to them: .squad/tools/dotnet-rules.py and sonar-rules.py write them as
# `suggestion`, which the Analyzer gate still reports in a changed file. The list only shrinks: {"S3776": "#123"}.
DOTNET_RULES_PENDING = {}

# Solution or project file the analyzer gate builds.
SOLUTION = "DockerUpdateGuard.slnx"

# Coverage gate (.squad/tools/coverage-check.py): lines and branch conditions on new/changed production lines
# (COVERAGE_CONDITIONS = False: lines only), and line coverage overall.
# COVERAGE_OVERALL_THRESHOLD may start below COVERAGE_THRESHOLD in a repository adopted with a coverage debt;
# it is never lowered and is raised towards COVERAGE_THRESHOLD as coverage improves.
COVERAGE_THRESHOLD = 80
COVERAGE_OVERALL_THRESHOLD = 80
COVERAGE_FORMAT = "cobertura"
COVERAGE_REPORT_GLOB = "TestResults/**/coverage.cobertura.xml"
COVERAGE_PATHSPECS = ["src/*.cs", "src/*.razor"]
COVERAGE_EXCLUDES = ["src/Tests/*", "src/DockerUpdateGuard.Data/Migrations/*"]  # tests and generated EF Core migrations
COVERAGE_TEST_PATHSPECS = ["src/Tests/*.cs"]  # a diff touching these is gated on overall coverage too

# Files that are inputs of the image build: a diff that changes one makes squad-next.py name the *Image build check*.
IMAGE_BUILD_INPUTS = [
    "Dockerfile*",
    ".dockerignore",
    "*.csproj",
    "*.props",
    "*.razor",
    "packages.lock.json",
    "*/wwwroot/*",
    "src/DockerUpdateGuard/entrypoint.sh",
    "*.globalconfig",
    ".editorconfig",
    "global.json",
]

# Size warnings (config-check.py, plan-check.py, decision-check.py): a file or a change past its limit is reported with
# what it needs.
PROJECT_MAX_GROWTH = 200  # words .squad/project.md may gain in one change (against the merge base with BASE_REF)
PROJECT_ENTRY_MAX_PROSE = 50  # prose words of one entry of .squad/project.md or *Test doubles* (no code spans, links)
TEST_DOUBLES_MAX_GROWTH = 100  # words *Test doubles* in docs/UNIT_TESTS.md may gain in one change
AREA_MAX_WORDS = 5000  # each area document in docs/areas/
RECORD_MAX_WORDS = 1500  # each unreleased decision record
RECORD_MAX_OPTIONS = 8  # the options under *Options considered* of an unreleased decision record

# Stale-figure check (.squad/tools/figure-check.py): values it does not search in the documentation (prose uses them
# for list items, steps and counts), and source files whose values it does not read (lock files, generated files).
FIGURE_TRIVIAL = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "100"]
FIGURE_EXCLUDES = ["packages.lock.json", "*.svg", "src/DockerUpdateGuard.Data/Migrations/*"]  # generated EF Core migrations
# Names with a number whose number is no figure (a product or game name such as "Anno 117").
FIGURE_NAMES = []

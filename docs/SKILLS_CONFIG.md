# LaptopTesterPro - Recommended Skills Configuration

## Quick Access Skills

This file lists the most relevant skills for LaptopTesterPro development.

### Core Development Skills

```yaml
development:
  - test-driven-development      # Use before implementing any feature
  - systematic-debugging          # Use when encountering bugs
  - architecture-patterns         # Use when designing system architecture
  - async-python-patterns         # Similar patterns for C# async/await
  - dependency-upgrade           # Use when upgrading NuGet packages
```

### Testing Skills

```yaml
testing:
  - tdd-workflow                 # TDD principles and cycle
  - tdd-red                      # Write failing tests first
  - tdd-green                    # Implement minimal code to pass
  - tdd-refactor                 # Refactor with confidence
  - playwright-skill             # Browser automation (for UI testing)
  - performance-testing-review   # Performance validation
```

### Security Skills

```yaml
security:
  - api-security-best-practices  # Secure API design
  - backend-security-coder       # Input validation, auth
  - auth-implementation-patterns # JWT, OAuth2, RBAC
  - cc-skill-security-review     # Security review checklist
```

### Documentation Skills

```yaml
documentation:
  - api-documentation-generator  # Generate API docs
  - architecture-patterns        # C4 diagrams, ADRs
```

## Skill Usage Examples

### Example 1: Adding New Feature (Battery Health Prediction)

```markdown
Step 1: Use test-driven-development
- Write tests for battery health prediction algorithm
- Define expected inputs/outputs
- Create test cases for edge cases

Step 2: Use tdd-red
- Write failing tests first
- Test battery data validation
- Test prediction accuracy

Step 3: Use tdd-green
- Implement minimal code to pass tests
- Add battery health prediction logic

Step 4: Use tdd-refactor
- Optimize algorithm
- Improve code readability
- Ensure tests still pass

Step 5: Use cc-skill-security-review
- Review input validation
- Check for potential vulnerabilities
- Validate data sanitization
```

### Example 2: Debugging Temperature Monitoring Issue

```markdown
Step 1: Use systematic-debugging
- Reproduce the issue
- Collect error logs
- Identify symptoms

Step 2: Analyze root cause
- Check LibreHardwareMonitor integration
- Verify sensor data collection
- Test async operations

Step 3: Fix with TDD
- Write test that reproduces bug
- Fix the issue
- Verify test passes
- Add regression test
```

### Example 3: Security Review for Anti-Spoofing

```markdown
Step 1: Use backend-security-coder
- Review input validation in AntiFakeService
- Check WMI query sanitization
- Validate registry access patterns

Step 2: Use api-security-best-practices
- Review Cloudflare AI API integration
- Check credential management
- Implement rate limiting

Step 3: Use cc-skill-security-review
- Complete security checklist
- Document security measures
- Plan penetration testing
```

## Skill Aliases (for quick access)

Create these aliases in your development environment:

```bash
# TDD workflow
alias tdd-start="# Use test-driven-development skill"
alias tdd-test="# Use tdd-red skill"
alias tdd-code="# Use tdd-green skill"
alias tdd-clean="# Use tdd-refactor skill"

# Debugging
alias debug="# Use systematic-debugging skill"

# Security
alias sec-review="# Use cc-skill-security-review skill"
alias sec-api="# Use api-security-best-practices skill"

# Architecture
alias arch="# Use architecture-patterns skill"
```

## Integration with CI/CD

### GitHub Actions Integration

```yaml
# .github/workflows/skills-check.yml
name: Skills Quality Check

on: [push, pull_request]

jobs:
  quality:
    runs-on: windows-latest
    steps:
      - uses: actions/checkout@v4
      
      # TDD Check
      - name: Verify tests exist
        run: |
          # Check that tests were written (TDD approach)
          dotnet test --list-tests
      
      # Security Check
      - name: Security scan
        run: |
          # Apply security-review skill principles
          dotnet list package --vulnerable
      
      # Architecture Check
      - name: Architecture validation
        run: |
          # Verify architecture patterns
          dotnet build --no-incremental
```

## Recommended Reading Order

1. **Start Here**: `test-driven-development`
2. **Then**: `systematic-debugging`
3. **Next**: `architecture-patterns`
4. **Important**: `api-security-best-practices`
5. **Advanced**: `backend-security-coder`

## Skill Locations

All skills are located in: `.agent/skills/`

### Most Used Skills Paths

```
.agent/skills/
├── testing/
│   ├── test-driven-development/
│   ├── tdd-workflow/
│   ├── systematic-debugging/
│   └── playwright-skill/
├── security/
│   ├── api-security-best-practices/
│   ├── backend-security-coder/
│   └── auth-implementation-patterns/
└── development/
    ├── architecture-patterns/
    ├── async-python-patterns/
    └── dependency-upgrade/
```

## Next Steps

1. ✅ Skills installed at `.agent/skills/`
2. 📖 Read `test-driven-development` skill
3. 🧪 Apply TDD to next feature
4. 🔒 Review security with `cc-skill-security-review`
5. 📊 Document architecture with `architecture-patterns`

## Support

For skill documentation, see:
- [SKILLS_GUIDE.md](./SKILLS_GUIDE.md) - Detailed guide
- [Skill Catalog](https://github.com/sickn33/antigravity-awesome-skills/blob/main/CATALOG.md)
- [Official Docs](https://github.com/sickn33/antigravity-awesome-skills)

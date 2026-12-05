---
description: How to test WPF desktop applications
---

# Testing WPF Apps

## Important Rules

1. **NEVER** use the browser subagent to test WPF desktop apps. WPF apps are native Windows applications, NOT web apps. The browser tool cannot interact with them.

2. To test a WPF app:
   - Build: `dotnet publish src/LaptopTesterPro.UI/LaptopTesterPro.UI.csproj -c Release -r win-x64 --self-contained false -o publish`
   - Run: `Start-Process "c:\MyApp2\LaptopTesterPro\publish\LaptopTesterPro.exe"`
   - Ask the USER to verify the UI visually and provide feedback/screenshots

3. For automated testing, use unit tests: `dotnet test`

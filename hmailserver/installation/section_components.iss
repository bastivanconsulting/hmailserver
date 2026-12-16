[Components]
Name: "server"; Description: "Server"; Types: full web custom
Name: "admintools"; Description: "Administrative tools"; Types: full web custom
; hMailWeb.exe refuses to run on other editions as well.
Name: "web"; Description: "Web interface, requires the ASP.NET Core Runtime 10"; Types: web; Check: IsWindowsServer

@echo off
title ArtCraft Gemini Web MCP Bridge (Port 3006)
echo ===================================================
echo   ArtCraft - Gemini Web MCP Proxy (Port 3006)
echo ===================================================
echo Endpoint SSE : http://localhost:3006/sse
echo Health Check : http://localhost:3006/healthz
echo Config       : %~dp0gemini-web-mcp.json
echo.
node "%~dp0gemini-proxy\node_modules\@srbhptl39\mcp-superassistant-proxy\dist\index.js" --config "%~dp0gemini-web-mcp.json" --outputTransport sse --port 3006 --healthEndpoint /healthz
pause

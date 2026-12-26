# Security Policy

## Supported Versions

| Version | Supported |
| --- | --- |
| v0.1.0 | Yes |
| v0.0.1 | No |

## Reporting a Vulnerability

Please report vulnerabilities privately. Do not open a public issue for security problems.

- Preferred: use GitHub private vulnerability reporting in the **Security** tab of this repository ("Report a vulnerability").
- Alternatively, email the maintainer at `1173906299@qq.com`.

When reporting, include the affected version, steps to reproduce, and the potential impact. Avoid including real API keys, access tokens, or private user data; redact them from logs and screenshots.

Please allow reasonable time for a response and fix before public disclosure.

## Scope

In scope:

- DshStarter source code and release executables in this repository.
- Handling of settings, environment variables, Web service URLs/tokens, and logs by DshStarter.

Out of scope:

- Vulnerabilities in Node.js, npm, `@deepseek-ai/dsh`, or DeepSeek services; report those to their respective maintainers.
- Issues that require an attacker to already control the local machine or the user's account.
- The `dsh.cmd` batch launcher panel is maintained alongside DshStarter; report issues in the actual dsh CLI upstream.

## Notes for Users

- Web service logs may contain access URLs with login tokens; do not share them publicly.
- API keys and custom API base URLs are read from environment variables and are not stored in DshStarter settings.

---

## 中文说明

- 支持的版本：v0.1.0（v0.0.1 不再支持）。
- 请勿通过公开 Issue 报告安全问题。优先使用仓库 **Security** 页面中的 GitHub 私密漏洞报告（"Report a vulnerability"），或发送邮件至 `1173906299@qq.com`。
- 报告中请包含版本、复现步骤和影响；请先对 API 密钥、访问令牌等敏感信息脱敏。
- 报告范围：DshStarter 源码与 Release 可执行文件，以及程序对设置、环境变量、Web 访问地址/令牌和日志的处理。Node.js、npm、`@deepseek-ai/dsh` 或 DeepSeek 服务自身的问题请向对应维护方反馈。
- Web 服务日志可能包含带登录令牌的访问地址，请勿公开分享。

---
name: agy
description: Ask Gemini Neon through the Antigravity CLI (agy). Use for logo and icon SVGs, mockups, a second opinion on design, code review, test ideas and README drafts in the TIP project.
---

# Ask Gemini Neon through agy

Always go through the wrapper. Run it from the project root in PowerShell:

```powershell
& .\.claude\skills\agy\ask-agy.ps1 -Prompt 'Short question' -TimeoutSec 180
& .\.claude\skills\agy\ask-agy.ps1 -PromptFile C:\path\prompt.txt -OutFile C:\path\answer.svg
```

- Use `-PromptFile` (UTF-8) for long or multi-line prompts.
- `-OutFile` saves the answer as UTF-8 and removes a Markdown fence that wraps the whole answer.
- Give the tool call a longer timeout than `-TimeoutSec`.

## Model

Gemini Neon only, exact name `gemini-4-neon-high`, fixed in the wrapper. Never switch to another model. If Neon is unavailable, tell the user.

## Use it for

Logo and icon SVGs, mockups, a second opinion on design, code review, test ideas, README drafts.

## Never send

Real IPs, MACs, customer names, passwords or tokens. Use `192.0.2.x` in examples. The wrapper does not filter the prompt, so check it before sending. In this project, `data/` and the `mac*` files may hold real device data: do not send their contents.

## Limits

- The wrapper runs agy in an empty temporary folder, so it cannot see the project. Put the code to review in the prompt.
- The prompt must fit a Windows command line, about 32000 characters.
- Each call is a new conversation with no memory of earlier ones.
- Never use `--dangerously-skip-permissions`.

## Errors

| Exit code | Meaning | What to do |
|---|---|---|
| 1 | agy missing or another failure | Read the details in the message |
| 2 | Bad arguments or prompt too long | Fix the call |
| 3 | Timeout | Raise `-TimeoutSec` or shorten the task |
| 4 | Empty output | Retry once, then tell the user |
| 5 | Sign-in needed | Ask the user to run `agy` and sign in |
| 6 | Quota exhausted | Check `agy usage` and tell the user |

## Check every answer

Claude checks every answer before using it: parse and view SVGs, verify review findings against the code, and run suggested tests.

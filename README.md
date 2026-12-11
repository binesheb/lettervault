# LetterVault

**Create. Number. Archive.**

Jayalakshmi Correspondence Management System (JCMS) — a centralised internal application for creating, numbering, generating and archiving official company correspondence.

## Current release
Version 0.1 foundation: local authentication, role-based access, dashboard, letter creation/editing, yearly reference numbering, searchable archive, PDF generation and private-volume storage, letterhead configuration, basic user administration and audit viewer.

## Stack
- ASP.NET Core 8 MVC
- Entity Framework Core 8 / Microsoft SQL Server
- BCrypt password hashing
- Bootstrap 5 and CKEditor 5
- QuestPDF
- Docker Compose

## Deployment
See docs/DEPLOYMENT.md. Copy .env.example to .env and set unique passwords. Never commit .env, secrets or production correspondence.

## Production readiness
This is an initial foundation, not a production-approved release. EF Core migrations, approved letterhead/PDF fidelity, full audit coverage, stronger authentication controls, HTTPS reverse-proxy validation, backup/restore tests, licensing review and security hardening remain required. Build verification must pass before deployment.

## Licence
Proprietary — Jayalakshmi Silks Pvt Ltd. All rights reserved.
# SQL Server z wyszukiwaniem pełnotekstowym: obraz Microsoftu go nie zawiera, a panel może z niego korzystać (EditorialSearch:Engine = FullText).
FROM mcr.microsoft.com/mssql/server:2022-latest
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl gnupg ca-certificates \
    && curl -fsSL https://packages.microsoft.com/keys/microsoft.asc | gpg --dearmor -o /usr/share/keyrings/microsoft-prod.gpg \
    && curl -fsSL https://packages.microsoft.com/config/ubuntu/22.04/mssql-server-2022.list -o /etc/apt/sources.list.d/mssql-server-2022.list \
    && apt-get update \
    && apt-get install -y --no-install-recommends mssql-server-fts \
    && apt-get clean && rm -rf /var/lib/apt/lists/*
USER mssql

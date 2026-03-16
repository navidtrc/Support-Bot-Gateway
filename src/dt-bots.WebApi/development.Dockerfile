# Use the ASP.NET base image
FROM mcr.microsoft.com/dotnet/aspnet:8.0.8-bookworm-slim-amd64 AS base

# Set the working directory
WORKDIR /app

# Copy the published files from the dt-bots.WebApi project
COPY publish/ ./

# Set the timezone
RUN ln -snf /usr/share/zoneinfo/Asia/Tehran /etc/localtime

ENV ASPNETCORE_ENVIRONMENT=Development

# Specify the entry point for the application
ENTRYPOINT ["dotnet", "dt-bots.WebApi.dll"]

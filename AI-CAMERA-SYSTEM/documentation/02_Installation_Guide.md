# Installation Guide (Local Development)

This guide covers how to set up the AI Camera Monitoring System for local development without Docker.

## Prerequisites
- Node.js (v18+)
- .NET 8 SDK
- Python 3.10+
- PostgreSQL 16
- RabbitMQ

## 1. Backend Setup (.NET)
1. Navigate to the backend folder:
   ```bash
   cd backend
   ```
2. Restore NuGet packages:
   ```bash
   dotnet restore
   ```
3. Configure `appsettings.Development.json` with your local PostgreSQL and RabbitMQ connection strings.
4. Apply Entity Framework Migrations:
   ```bash
   dotnet ef database update --project src/Infrastructure --startup-project src/API
   ```
5. Run the API:
   ```bash
   dotnet run --project src/API
   ```

## 2. AI Service Setup (Python)
1. Navigate to the AI service folder:
   ```bash
   cd ai-service
   ```
2. Create and activate a virtual environment:
   ```bash
   python -m venv venv
   source venv/bin/activate  # On Windows: venv\Scripts\activate
   ```
3. Install dependencies:
   ```bash
   pip install -r requirements.txt
   ```
4. Run the FastAPI server:
   ```bash
   uvicorn app.main:app --reload --port 8000
   ```

## 3. Frontend Setup (React)
1. Navigate to the frontend folder:
   ```bash
   cd frontend
   ```
2. Install NPM dependencies:
   ```bash
   npm install
   ```
3. Start the Vite development server:
   ```bash
   npm run dev
   ```
4. Access the dashboard at `http://localhost:5173`.

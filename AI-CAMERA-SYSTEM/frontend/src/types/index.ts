// =============================================================================
// AI-CAMERA-SYSTEM — Frontend TypeScript Type Definitions
// =============================================================================

// ── Enums ─────────────────────────────────────────────────────────────────────

export type CameraStatus    = 'active' | 'inactive' | 'error' | 'maintenance'
export type DetectionStatus = 'pending' | 'processing' | 'completed' | 'failed'
export type AlertSeverity   = 'low' | 'medium' | 'high' | 'critical'
export type AlertStatus     = 'open' | 'acknowledged' | 'resolved' | 'dismissed'
export type UserRole        = 'admin' | 'operator' | 'viewer'

// ── Domain Models ─────────────────────────────────────────────────────────────

export interface Location {
  id: string
  name: string
  address?: string
  latitude?: number
  longitude?: number
  timezone: string
  createdAt: string
  updatedAt: string
}

export interface Camera {
  id: string
  locationId: string
  location?: Location
  name: string
  description?: string
  streamUrl: string
  status: CameraStatus
  resolutionWidth?: number
  resolutionHeight?: number
  fps: number
  isActive: boolean
  lastSeenAt?: string
  createdAt: string
  updatedAt: string
}

export interface BoundingBox {
  label: string
  confidence: number
  x: number
  y: number
  width: number
  height: number
  trackId?: number
}

export interface Detection {
  id: string
  jobId: string
  cameraId: string
  camera?: Camera
  frameNumber: number
  aiDetectedAt: string
  confidence: number
  label: string
  bboxX: number
  bboxY: number
  bboxWidth: number
  bboxHeight: number
  thumbnailPath?: string
  rawFramePath?: string
  createdAt: string
}

export interface Alert {
  id: string
  detectionId?: string
  detection?: Detection
  cameraId: string
  camera?: Camera
  severity: AlertSeverity
  status: AlertStatus
  title: string
  description?: string
  acknowledgedBy?: string
  acknowledgedAt?: string
  resolvedAt?: string
  createdAt: string
  updatedAt: string
}

export interface User {
  id: string
  username: string
  email: string
  role: UserRole
  firstName?: string
  lastName?: string
  isActive: boolean
  lastLoginAt?: string
  createdAt: string
}

// ── API Response Wrappers ─────────────────────────────────────────────────────

export interface PaginatedResponse<T> {
  data: T[]
  total: number
  page: number
  pageSize: number
  totalPages: number
}

export interface ApiError {
  title: string
  status: number
  detail?: string
  errors?: Record<string, string[]>
}

// ── Auth ──────────────────────────────────────────────────────────────────────

export interface LoginRequest {
  username: string
  password: string
}

export interface AuthResponse {
  accessToken: string
  refreshToken: string
  expiresIn: number
  user: User
}

// ── Dashboard KPIs ────────────────────────────────────────────────────────────

export interface DashboardStats {
  totalCameras: number
  activeCameras: number
  detectionsToday: number
  openAlerts: number
  criticalAlerts: number
  avgConfidence: number
}

// ── SignalR Real-time Payloads ─────────────────────────────────────────────────

export interface AlertNotification {
  alertId: string
  cameraId: string
  cameraName: string
  severity: AlertSeverity
  title: string
  timestamp: string
}

export interface DetectionNotification {
  cameraId: string
  frameNumber: number
  timestamp: string
  phoneDetected: boolean
  totalPhones: number
  detections: BoundingBox[]
}

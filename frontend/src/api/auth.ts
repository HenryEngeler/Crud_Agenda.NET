import { http } from './http'

export interface User {
  id: string
  name: string
  email: string
}

export interface AuthResponse {
  accessToken: string
  expiresAt: string
  user: User
}

export interface LoginRequest {
  email: string
  password: string
}

export interface RegisterRequest extends LoginRequest {
  name: string
}

export const authApi = {
  async login(body: LoginRequest): Promise<AuthResponse> {
    return (await http.post<AuthResponse>('/auth/login', body)).data
  },

  async register(body: RegisterRequest): Promise<AuthResponse> {
    return (await http.post<AuthResponse>('/auth/register', body)).data
  },
}

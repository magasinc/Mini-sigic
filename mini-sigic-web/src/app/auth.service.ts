import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { switchMap, map } from 'rxjs';


export interface UsuarioSesion {
  id: number | string;
  nombre: string;
  roles: string;
}

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private http = inject(HttpClient);
  
  login(correo: string, password: string) {
    return this.obtenerCsrf().pipe(
      switchMap(() => this.http.post<UsuarioSesion>('/api/auth/login', { correo, password })),
      switchMap(usuario => this.obtenerCsrf().pipe(map(() => usuario)))
    );
  }

  me() {
    return this.obtenerCsrf().pipe(
      switchMap(() => this.http.get<UsuarioSesion>('/api/auth/me'))
    );
  }

  obtenerCsrf() {
    return this.http.get<{ token: string }>('/api/auth/csrf');
  }

  logout() {
    return this.obtenerCsrf().pipe(
      switchMap(() => this.http.post<void>('/api/auth/logout', {})),
      switchMap(() => this.obtenerCsrf().pipe(map(() => undefined)))
    );
  }

  registro(nombre: string, correo: string, password: string) {
    return this.obtenerCsrf().pipe(
      switchMap(() => this.http.post<UsuarioSesion>('/api/auth/registro', { nombre, correo, password }))
    );
  }




}

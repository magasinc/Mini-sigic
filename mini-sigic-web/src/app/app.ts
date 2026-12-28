import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import {FormsModule} from '@angular/forms';
import { AuthService, UsuarioSesion } from './auth.service';

interface Incidencia {
  id: number;
  descripcion: string;
  ubicacion: string;
  estado: string;
}

@Component({
  imports: [FormsModule],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  private readonly http = inject(HttpClient);
  private auth = inject(AuthService);
  usuario = signal<UsuarioSesion | null>(null);
  correoLogin = '';
  passwordLogin = '';
  nombreRegistro = '';
  correoRegistro = '';
  passwordRegistro = '';
  
  readonly incidencias = signal<Incidencia[]>([]);

  ngOnInit() {
    /*this.http.get<Incidencia[]>('/api/incidencias').subscribe({
      next: (datos) => this.incidencias.set(datos),
      error: (error) => console.error('No se pudieron cargar las incidencias', error),
    });*/
    this.auth.me().subscribe({
      next: (usuario) => {
        this.usuario.set(usuario);
        this.buscarIncidencias();
      },
      error: () => this.usuario.set(null),
    });      

  }


  descripcion = "";
  ubicacion = "";
  mensaje_error = signal<string>("");
  guardando = signal<boolean>(false);
  idEnEdicion: number | null = null;
  filtroUbicacion = "";
  filtroEstado = "";
  
  agregarIncidencia() {
    const descripcion = this.descripcion.trim();
    const ubicacion = this.ubicacion.trim();

    if (!descripcion || !ubicacion) {
      this.mensaje_error.set('Por favor, completa todos los campos.');
      return;
    }
    if (this.idEnEdicion !== null) {
      this.http.put<Incidencia>(`/api/incidencias/${this.idEnEdicion}`, { descripcion, ubicacion }).subscribe({
        next: (actualizada) => {
          this.guardando.set(false);
          this.incidencias.update((lista) => lista.map((incidencia) => incidencia.id === actualizada.id ? actualizada : incidencia));
          this.idEnEdicion = null;
          this.descripcion = '';
          this.ubicacion = '';
        },
        error: () => {
          this.guardando.set(false);
          this.mensaje_error.set('No se pudo actualizar la incidencia. Intenta de nuevo.');
        },
      });
      return;
    }

    this.mensaje_error.set('');
    this.guardando.set(true);
    this.http.post<Incidencia>('/api/incidencias', { descripcion, ubicacion }).subscribe({
      next: (guardada) => {
        this.guardando.set(false);
        this.incidencias.update((lista) => [...lista, guardada]);
        this.descripcion = '';
        this.ubicacion = '';
      },
      error: () => {
        
        this.guardando.set(false);
        this.mensaje_error.set('No se pudo guardar la incidencia. Intenta de nuevo.');
      },
    });
  }

  editarIncidencia(incidencia: Incidencia) {
    this.idEnEdicion = incidencia.id;
    this.descripcion = incidencia.descripcion;
    this.ubicacion = incidencia.ubicacion;
  }


  eliminarIncidencia(id: number) {
    if (!confirm('¿Estás seguro de que deseas eliminar esta incidencia?')) {
      return;
    }
    this.http.delete<void>(`/api/incidencias/${id}`).subscribe({
      next: () => {
        this.incidencias.update((lista) => lista.filter((incidencia) => incidencia.id !== id));
      },
      error: () => {
        this.mensaje_error.set('No se pudo eliminar la incidencia. Intenta de nuevo.');
      },
    });
  }

  buscarIncidencias() {
    const ubicacion = this.filtroUbicacion.trim();
    this.http.get<Incidencia[]>(`/api/incidencias?ubicacion=${encodeURIComponent(ubicacion)}&estado=${encodeURIComponent(this.filtroEstado)}`).subscribe({
      next: (datos) => this.incidencias.set(datos),
      error: (error) => console.error('No se pudieron cargar las incidencias', error),
    });
  }

  cambiarEstado(id: number, nuevoEstado: string) {
    this.http.patch<Incidencia>(`/api/incidencias/${id}/estado`, { nuevoEstado }).subscribe({
        next: (actualizada) => {
          this.incidencias.update(lista => lista.map(i => i.id === actualizada.id ? actualizada : i));
        },
        error: () => {
          this.mensaje_error.set('No se pudo cambiar el estado.');
        },
    });
  
  }

  iniciarSesion() {
    this.auth.login(this.correoLogin, this.passwordLogin).subscribe({
      next: (usuario) => {
        this.usuario.set(usuario);
        this.buscarIncidencias();
        this.passwordLogin = '';
      },
      error: () => {
        this.passwordLogin = '';
        this.mensaje_error.set('Correo o contraseña incorrectos.');
      },
    });
  }

  cerrarSesion() {
    this.auth.logout().subscribe({
      next: () => {
        this.usuario.set(null);
        this.incidencias.set([]);
      },
      error: () => {
        this.mensaje_error.set('No se pudo cerrar sesión. Intenta de nuevo.');
      },
    });


  }

  registrarUsuario() {
    this.auth.registro(this.nombreRegistro, this.correoRegistro, this.passwordRegistro).subscribe({
      next: () => {
        this.correoLogin = this.correoRegistro;
        this.nombreRegistro = '';
        this.correoRegistro = '';
        this.passwordRegistro = '';
        this.mensaje_error.set('');
        alert('Registro exitoso. Ya puedes iniciar sesión.');
      },
      error: () => {
        this.mensaje_error.set('No se pudo registrar el usuario. Intenta de nuevo.');
      },
    });
  }
}
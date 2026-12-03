import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject } from '@angular/core';
import { FormsModule, NgForm } from '@angular/forms';

interface Todo {
  id: number;
  title: string;
  description: string | null;
  isCompleted: boolean;
  createdAt: string;
}

interface TodoRequest {
  title: string;
  description: string | null;
  isCompleted: boolean;
}

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './app.component.html'
})
export class AppComponent implements OnInit {
  private readonly http = inject(HttpClient);
  tasks: Todo[] = [];
  title = '';
  description = '';
  editing: Todo | null = null;
  loading = false;
  saving = false;
  error = '';

  ngOnInit(): void {
    this.loadTasks();
  }

  loadTasks(): void {
    this.loading = true;
    this.error = '';
    this.http.get<Todo[]>('/api/tasks').subscribe({
      next: tasks => {
        this.tasks = tasks;
        if (this.editing) {
          this.editing = tasks.find(task => task.id === this.editing?.id) ?? this.editing;
        }
        this.loading = false;
      },
      error: () => { this.loading = false; this.error = 'Nem sikerült betölteni a feladatokat.'; }
    });
  }

  edit(task: Todo): void {
    this.editing = task;
    this.title = task.title;
    this.description = task.description ?? '';
  }

  cancel(form: NgForm): void {
    this.editing = null;
    form.resetForm({ title: '', description: '' });
  }

  save(form: NgForm): void {
    if (form.invalid || !this.title.trim() || this.saving || this.loading) return;
    const request: TodoRequest = {
      title: this.title.trim(),
      description: this.description.trim() || null,
      isCompleted: this.editing?.isCompleted ?? false
    };
    this.saving = true;
    this.error = '';
    const operation = this.editing
      ? this.http.put<void>(`/api/tasks/${this.editing.id}`, request)
      : this.http.post<void>('/api/tasks', request);
    operation.subscribe({
      next: () => { this.saving = false; this.cancel(form); this.loadTasks(); },
      error: () => { this.saving = false; this.error = 'Nem sikerült menteni a feladatot.'; }
    });
  }

  toggle(task: Todo, event: Event): void {
    if (this.saving || this.loading) return;
    this.saving = true;
    this.error = '';
    const request: TodoRequest = {
      title: task.title,
      description: task.description,
      isCompleted: !task.isCompleted
    };
    this.http.put<void>(`/api/tasks/${task.id}`, request).subscribe({
      next: () => { this.saving = false; this.loadTasks(); },
      error: () => {
        if (event.target instanceof HTMLInputElement) event.target.checked = task.isCompleted;
        this.saving = false;
        this.error = 'Nem sikerült módosítani a feladat állapotát.';
      }
    });
  }

  delete(task: Todo): void {
    if (this.saving || this.loading || !window.confirm(`Törlöd ezt a feladatot: ${task.title}?`)) return;
    this.saving = true;
    this.error = '';
    this.http.delete<void>(`/api/tasks/${task.id}`).subscribe({
      next: () => {
        this.saving = false;
        if (this.editing?.id === task.id) {
          this.editing = null;
          this.title = '';
          this.description = '';
        }
        this.loadTasks();
      },
      error: () => { this.saving = false; this.error = 'Nem sikerült törölni a feladatot.'; }
    });
  }
}

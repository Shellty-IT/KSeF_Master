// src/services/clientService.ts
import { STORAGE_KEYS } from '../constants/storage';

export interface Client {
    id: number;
    name: string;
    nip: string;
    address: string;
    bankAccount?: string;
    email?: string;
    phone?: string;
    createdAt?: string;
    updatedAt?: string;
}

// Pobiera wszystkich klientów
export function getClients(): Client[] {
    try {
        const data = localStorage.getItem(STORAGE_KEYS.clients);
        return data ? JSON.parse(data) : [];
    } catch (error) {
        console.error("Error reading clients from localStorage", error);
        return [];
    }
}

// Zapisuje klienta (dodaje nowego lub aktualizuje istniejącego)
export function saveClient(client: Omit<Client, 'id'> & { id?: number }): Client {
    const clients = getClients();
    const now = new Date().toISOString();

    if (client.id) {
        // Aktualizacja
        const index = clients.findIndex(c => c.id === client.id);
        if (index > -1) {
            clients[index] = {
                ...clients[index],
                ...client,
                updatedAt: now,
            } as Client;
            localStorage.setItem(STORAGE_KEYS.clients, JSON.stringify(clients));
            return clients[index];
        }
    }

    // Dodanie nowego
    const newClient: Client = {
        ...client,
        id: Date.now(),
        createdAt: now,
        updatedAt: now,
    };
    clients.push(newClient);
    localStorage.setItem(STORAGE_KEYS.clients, JSON.stringify(clients));
    return newClient;
}

// Usuwa klienta
export function deleteClient(id: number): boolean {
    const clients = getClients();
    const filtered = clients.filter(c => c.id !== id);

    if (filtered.length === clients.length) return false;

    localStorage.setItem(STORAGE_KEYS.clients, JSON.stringify(filtered));
    return true;
}

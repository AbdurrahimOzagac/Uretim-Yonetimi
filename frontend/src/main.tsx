import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router'
import { ApiError } from './api/client.ts'
import App from './App.tsx'
import './index.css'

// 404 veya 400 tekrar denenince değişmez; yalnızca bağlantı ve sunucu hataları bir kez daha denenir.
const retryOnce = (failures: number, error: Error) =>
  failures < 1 && !(error instanceof ApiError && error.status >= 400 && error.status < 500)

// Sunucudan gelen verinin cache'ini, yüklenme ve hata durumlarını yönetir.
const queryClient = new QueryClient({
  defaultOptions: { queries: { staleTime: 10_000, retry: retryOnce } },
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>
        <App />
      </BrowserRouter>
    </QueryClientProvider>
  </StrictMode>,
)

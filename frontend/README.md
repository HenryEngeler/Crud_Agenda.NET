# Agenda de Contatos — front

Vue 3 + Vite + TypeScript + PrimeVue. Visão geral, arquitetura e como rodar tudo (inclusive com
Docker) estão no [README da raiz](../README.md).

```bash
npm ci
npm run dev              # http://localhost:5173 (repassa /api para http://localhost:5080)
npm run test:unit        # Vitest em modo watch (use -- --run para rodar uma vez)
npm run test:coverage    # cobertura, meta de 80% de linhas e funções
npm run type-check
npm run lint
npm run build            # gera dist/ (servido pelo nginx na imagem Docker)
```

Outro endereço para a API em desenvolvimento: `VITE_API_PROXY=http://host:porta npm run dev`.

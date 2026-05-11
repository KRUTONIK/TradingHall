import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:retail_loyalty_mobile/data/repositories/loyalty_repository.dart';
import 'package:retail_loyalty_mobile/domain/models/token_session.dart';
import 'package:retail_loyalty_mobile/presentation/auth_bloc/auth_bloc.dart';
import 'package:retail_loyalty_mobile/presentation/auth_bloc/auth_event.dart';
import 'package:retail_loyalty_mobile/presentation/offers_bloc/offers_bloc.dart';
import 'package:retail_loyalty_mobile/presentation/offers_bloc/offers_event.dart';
import 'package:retail_loyalty_mobile/presentation/offers_page/offers_page.dart';
import 'package:retail_loyalty_mobile/presentation/profile_bloc/profile_bloc.dart';
import 'package:retail_loyalty_mobile/presentation/profile_bloc/profile_event.dart';
import 'package:retail_loyalty_mobile/presentation/profile_page/profile_page.dart';

class AppShell extends StatelessWidget {
  final TokenSession session;

  const AppShell({required this.session, super.key});

  @override
  Widget build(BuildContext context) {
    return MultiBlocProvider(
      providers: [
        BlocProvider<ProfileBloc>(
          lazy: false,
          create: (context) => ProfileBloc(context.read<LoyaltyRepository>())..add(const ProfileLoadRequested()),
        ),
        BlocProvider<OffersBloc>(
          lazy: false,
          create: (context) => OffersBloc(context.read<LoyaltyRepository>())..add(const OffersLoadRequested()),
        ),
      ],
      child: const _AppShellView(),
    );
  }
}

class _AppShellView extends StatefulWidget {
  const _AppShellView();

  @override
  State<_AppShellView> createState() => _AppShellViewState();
}

class _AppShellViewState extends State<_AppShellView> {
  int _currentIndex = 0;

  @override
  Widget build(BuildContext context) {
    final pages = const [ProfilePage(), OffersPage()];
    final titles = const ['Моя карта', 'Предложения'];

    return Scaffold(
      appBar: AppBar(
        title: Text(titles[_currentIndex]),
        actions: [
          IconButton(
            tooltip: 'Выйти',
            onPressed: () => context.read<AuthBloc>().add(const AuthLogoutRequested()),
            icon: const Icon(Icons.logout),
          ),
        ],
      ),
      body: IndexedStack(index: _currentIndex, children: pages),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _currentIndex,
        onDestinationSelected: (index) => setState(() => _currentIndex = index),
        destinations: const [
          NavigationDestination(icon: Icon(Icons.account_circle_outlined), selectedIcon: Icon(Icons.account_circle), label: 'Профиль'),
          NavigationDestination(icon: Icon(Icons.local_offer_outlined), selectedIcon: Icon(Icons.local_offer), label: 'Предложения'),
        ],
      ),
    );
  }
}

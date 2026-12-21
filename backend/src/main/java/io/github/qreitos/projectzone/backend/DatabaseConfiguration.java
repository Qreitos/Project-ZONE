package io.github.qreitos.projectzone.backend;

import io.quarkus.flyway.FlywayConfigurationCustomizer;
import io.quarkus.runtime.StartupEvent;
import io.quarkus.runtime.configuration.ConfigUtils;
import jakarta.enterprise.event.Observes;
import jakarta.inject.Inject;
import jakarta.inject.Singleton;
import org.eclipse.microprofile.config.Config;
import org.flywaydb.core.api.configuration.FluentConfiguration;

@Singleton
public class DatabaseConfiguration implements FlywayConfigurationCustomizer {
    @Inject Config config;

    // Flyway calls this before load() and before any automatic migration.
    @Override
    public void customize(FluentConfiguration configuration) {
        validate();
    }

    // An inactive datasource can also deactivate Flyway and its customizer.
    void onStart(@Observes StartupEvent event) {
        validate();
    }

    private void validate() {
        if (!ConfigUtils.isProfileActive("prod") && !ConfigUtils.isProfileActive("test")) {
            return;
        }
        if (!config.getOptionalValue("quarkus.datasource.active", Boolean.class).orElse(true)) {
            throw new IllegalStateException("Required datasource is inactive");
        }
        require("ZONE_DB_URL", "jdbc.url", "jdbc-url");
        require("ZONE_DB_USER", "username", "username");
        require("ZONE_DB_PASSWORD", "password", "password");
    }

    private void require(String key, String datasourceKey, String flywayKey) {
        String expected = config.getOptionalValue(key, String.class).orElse("");
        if (expected.isBlank()) {
            throw new IllegalStateException("Missing required database setting " + key);
        }
        String actual = config.getOptionalValue("quarkus.datasource." + datasourceKey, String.class).orElse("");
        String migration = config.getOptionalValue("quarkus.flyway." + flywayKey, String.class).orElse(actual);
        if (!expected.equals(actual) || !expected.equals(migration)
                || !expected.equals(System.getProperty(key, expected))) {
            throw new IllegalStateException("Conflicting database setting " + key);
        }
    }
}
